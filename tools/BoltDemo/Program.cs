using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace BoltDemo
{
    /// <summary>
    /// Builds in the running SOLIDWORKS, without Toolbox, an M10x40 hex flange bolt, an M10 wing nut screwed on it,
    /// their assembly and a 3-sheet A3 drawing (assembly, bolt, nut) with tolerances, fit, GD&amp;T and title block,
    /// plus a PDF of the drawing.
    /// Usage: BoltDemo [--out folder] [--overwrite] | BoltDemo --probe
    /// SOLIDWORKS must be running with no document open.
    /// </summary>
    internal static class Program
    {
        private const string DefaultFolder = @"C:\Users\User\Documents\cad-projects\sw-bolt-demo";

        [STAThread]
        private static int Main(string[] args)
        {
            string folder = DefaultFolder;
            bool overwrite = false;
            bool probe = false;
            bool modelsOnly = false;
            bool stageOnly = false;
            bool inspect = false;
            string publishFrom = null;
            string images = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--overwrite") overwrite = true;
                else if (args[i] == "--probe") probe = true;
                else if (args[i] == "--models") modelsOnly = true;
                else if (args[i] == "--stage") stageOnly = true;
                else if (args[i] == "--inspect") inspect = true;
                else if (args[i] == "--publish" && i + 1 < args.Length) publishFrom = args[++i];
                else if (args[i] == "--out" && i + 1 < args.Length) folder = args[++i];
                else if (args[i] == "--images" && i + 1 < args.Length) images = args[++i];
                else
                {
                    Console.Error.WriteLine("Usage: BoltDemo [--out folder] [--overwrite] [--models | --stage | --publish built-folder] | BoltDemo --probe | BoltDemo [--out folder] --images folder");
                    return 2;
                }
            }

            ISldWorks app = null;
            bool? inputDimValOnCreate = null;
            bool startedClean = false;
            string staging = null;
            try
            {
                try
                {
                    app = (ISldWorks)Marshal.GetActiveObject("SldWorks.Application");
                }
                catch (COMException)
                {
                    throw new DemoException("SOLIDWORKS is not running. Start it, close every document, then run again.");
                }
                Log.Step("SOLIDWORKS " + app.RevisionNumber() + ", language \"" + app.GetCurrentLanguage() + "\", "
                    + app.GetDocumentCount() + " document(s) open");
                if (inspect)
                {
                    Inspect(app, new Design(folder).PathOf(Design.Drawing));
                    return 0;
                }
                if (images != null)
                {
                    SheetImages(app, new Design(folder).PathOf(Design.Drawing), images);
                    return 0;
                }
                Sw.Require(app.GetDocumentCount() == 0, "Close every document in SOLIDWORKS first (" + app.GetDocumentCount() + " open: "
                    + string.Join(", ", Sw.Items<IModelDoc2>(app.GetDocuments()).Select(d => d.GetPathName() is string p && p.Length > 0 ? p : d.GetTitle())) + ").");
                startedClean = true;

                inputDimValOnCreate = app.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate);
                app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, false);

                string sheetFormat = FindFile(app, swUserPreferenceStringValue_e.swFileLocationsSheetFormat, "sheetformat", "a3 - iso.slddrt");
                string bomTemplate = FindFile(app, swUserPreferenceStringValue_e.swFileLocationsBOMTemplates, null, "bom-standard.sldbomtbt");
                Log.Info("sheet format: " + sheetFormat);
                Log.Info("BOM template: " + bomTemplate);

                if (probe)
                {
                    Probe(app, sheetFormat);
                    return 0;
                }
                Design design = new Design(folder);
                List<string> existing = design.AllFiles.Where(File.Exists).ToList();
                if (existing.Count > 0)
                {
                    Sw.Require(overwrite, "These files already exist (use --overwrite to replace them):" + System.Environment.NewLine + "  "
                        + string.Join(System.Environment.NewLine + "  ", existing));
                }

                // Everything is built in a temporary folder; the files of the output folder are replaced only once all
                // of it has succeeded.
                // --stage stops there, leaving the files in the temporary folder to be checked (DrawCheck); --publish
                // then takes that folder and does the replacement.
                Design build;
                if (publishFrom != null)
                {
                    staging = Path.GetFullPath(publishFrom);
                    build = new Design(staging);
                    List<string> missing = build.AllFiles.Where(f => !File.Exists(f)).ToList();
                    Sw.Require(missing.Count == 0, "Missing in " + staging + ": " + string.Join(", ", missing.Select(Path.GetFileName)));
                    Log.Info("publishing the files built in " + staging);
                }
                else
                {
                    staging = Path.Combine(Path.GetTempPath(), "BoltDemo-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                    Directory.CreateDirectory(staging);
                    Log.Info("building in " + staging);
                    build = new Design(staging);
                    new BoltPart(app, build).Build();
                    new NutPart(app, build).Build();
                    new BoltAssembly(app, build).Build();
                    if (modelsOnly)
                    {
                        // Parts and assembly only, left in the temporary folder; the output folder is not touched.
                        Sw.Require(app.GetDocumentCount() == 0, app.GetDocumentCount() + " documents are still open at the end.");
                        Log.Step("Done (models only): " + staging);
                        return 0;
                    }
                    // The drawing views are created on the models' active configuration: Simplifiee while the drawing is
                    // made, then Detaillee again (the views keep Simplifiee).
                    ActiveConfiguration(app, build, ModelledThread.Simplified);
                    new BoltDrawing(app, build, sheetFormat, bomTemplate).Build();
                    ActiveConfiguration(app, build, ModelledThread.Detailed);
                    Sw.Require(app.GetDocumentCount() == 0, app.GetDocumentCount() + " documents are still open at the end.");
                    if (stageOnly)
                    {
                        Log.Step("Done (staged, not published): " + staging);
                        return 0;
                    }
                }

                Publish(app, build, design);
                Directory.Delete(staging, true);
                staging = null;
                Log.Step("Done: " + string.Join(", ", design.AllFiles.Select(Path.GetFileName)) + " in " + folder);
                return 0;
            }
            catch (DemoException ex)
            {
                Console.Error.WriteLine("FAILED: " + ex.Message);
                CloseAfterFailure(app, startedClean);
                return 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("FAILED: " + ex.GetType().Name + ": " + ex.Message + System.Environment.NewLine + ex.StackTrace);
                CloseAfterFailure(app, startedClean);
                return 1;
            }
            finally
            {
                if (staging != null)
                {
                    Console.Error.WriteLine("The files of " + folder + " were not changed. This run's files are in " + staging + ".");
                }
                if (app != null && inputDimValOnCreate.HasValue)
                {
                    app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, inputDimValOnCreate.Value);
                }
            }
        }

        private static void CloseAfterFailure(ISldWorks app, bool startedClean)
        {
            if (app != null && startedClean && app.GetDocumentCount() > 0)
            {
                Console.Error.WriteLine("Closing the " + app.GetDocumentCount() + " documents left open by this run, without saving.");
                app.CloseAllDocuments(true);
            }
        }

        /// <summary>Replaces the files of the output folder by those built in the temporary folder: the previous files are
        /// moved aside, the new ones copied, the references of the assembly and the drawing pointed at the output folder,
        /// then everything is checked. On any failure the previous files are put back.</summary>
        private static void Publish(ISldWorks app, Design build, Design final)
        {
            Log.Step("Publish to " + final.Folder);
            Directory.CreateDirectory(final.Folder);
            string backup = Path.Combine(build.Folder, "previous");
            List<string> previous = final.AllFiles.Where(File.Exists).ToList();
            List<string> copied = new List<string>();
            try
            {
                foreach (string file in previous)
                {
                    Directory.CreateDirectory(backup);
                    File.Move(file, Path.Combine(backup, Path.GetFileName(file)));
                }
                foreach (string file in build.AllFiles)
                {
                    string target = Path.Combine(final.Folder, Path.GetFileName(file));
                    File.Copy(file, target);
                    copied.Add(target);
                }
                foreach (string referencing in new[] { Design.Assembly, Design.Drawing })
                {
                    foreach (string model in new[] { Design.Bolt, Design.Nut, Design.Assembly }.Where(m => m != referencing))
                    {
                        bool replaced = app.ReplaceReferencedDocument(final.PathOf(referencing), build.PathOf(model), final.PathOf(model));
                        Log.Info(referencing + ": reference to " + model + (replaced ? " moved to the output folder" : " not replaced (not referenced)"));
                    }
                    string[] dependencies = Sw.Items<string>(app.GetDocumentDependencies2(final.PathOf(referencing), false, false, false));
                    List<string> paths = dependencies.Where((s, i) => i % 2 == 1).ToList();
                    Log.Fact(referencing + " references " + string.Join(", ", paths));
                    Sw.Require(paths.Count > 0 && paths.All(p => string.Equals(Path.GetDirectoryName(p), final.Folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)),
                        referencing + " still references files outside " + final.Folder + ".");
                }
                VerifyOutputs(app, final);
            }
            catch
            {
                if (app.GetDocumentCount() > 0)
                {
                    app.CloseAllDocuments(true);
                }
                copied.Where(File.Exists).ToList().ForEach(File.Delete);
                foreach (string file in previous)
                {
                    File.Move(Path.Combine(backup, Path.GetFileName(file)), file);
                }
                Console.Error.WriteLine("Publishing failed: the previous files are back in " + final.Folder + ".");
                throw;
            }
            Log.Info("previous files replaced: " + (previous.Count == 0 ? "none" : string.Join(", ", previous.Select(Path.GetFileName))));
        }

        /// <summary>The delivered files, opened from the output folder: one cosmetic thread in each part's tree, the drawing
        /// opens with its models from the output folder, and the PDF has the 3 sheets.</summary>
        private static void VerifyOutputs(ISldWorks app, Design final)
        {
            foreach (var (file, callout) in new[] { (Design.Bolt, "M10x1,5 - 6g"), (Design.Nut, "M10x1,5 - 6H") })
            {
                IModelDoc2 part = Open(app, final.PathOf(file), swDocumentTypes_e.swDocPART);
                BoltPart.RequireThread(part, callout);
                string[] configurations = Sw.Items<string>(part.GetConfigurationNames());
                Log.Fact(file + ": configurations " + string.Join(", ", configurations) + ", active "
                    + ((IConfiguration)part.GetActiveConfiguration()).Name);
                Sw.Require(configurations.Contains(ModelledThread.Detailed) && configurations.Contains(ModelledThread.Simplified),
                    file + " does not have the configurations " + ModelledThread.Detailed + " and " + ModelledThread.Simplified + ".");
                app.CloseDoc(part.GetTitle());
            }
            IModelDoc2 drawing = Open(app, final.PathOf(Design.Drawing), swDocumentTypes_e.swDocDRAWING);
            foreach (object[] sheetViews in Sw.Items<object[]>(((IDrawingDoc)drawing).GetViews()))
            {
                foreach (IView view in sheetViews.Skip(1).Cast<IView>())
                {
                    Sw.Require(view.ReferencedConfiguration == ModelledThread.Simplified, "The drawing view " + view.GetName2() + " shows "
                        + view.ReferencedConfiguration + " instead of " + ModelledThread.Simplified + ".");
                }
            }
            Log.Fact("every drawing view shows the configuration " + ModelledThread.Simplified);
            foreach (string model in new[] { Design.Bolt, Design.Nut, Design.Assembly })
            {
                IModelDoc2 loaded = app.GetOpenDocumentByName(final.PathOf(model)) as IModelDoc2;
                Sw.Require(loaded != null, "Opening the drawing did not load " + final.PathOf(model) + ".");
            }
            int sheets = ((IDrawingDoc)drawing).GetSheetCount();
            app.CloseAllDocuments(true);
            Log.Fact("drawing opens with its 3 models from " + final.Folder + ", " + sheets + " sheets");

            string pdf = File.ReadAllText(final.PathOf(Design.Pdf), System.Text.Encoding.GetEncoding(28591));
            int pages = System.Text.RegularExpressions.Regex.Matches(pdf, @"/Type\s*/Page(?![s\w])").Count;
            if (pages == 0)
            {
                // Page objects in compressed object streams: the page count of the page tree instead.
                pages = System.Text.RegularExpressions.Regex.Matches(pdf, @"/Count\s+(\d+)").Cast<System.Text.RegularExpressions.Match>()
                    .Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max();
            }
            Log.Fact("PDF " + Design.Pdf + ": " + pages + " pages, " + new FileInfo(final.PathOf(Design.Pdf)).Length / 1024 + " KB");
            Sw.Require(sheets == 3 && pages == 3, "Expected 3 sheets and 3 PDF pages.");
        }

        private static IModelDoc2 Open(ISldWorks app, string path, swDocumentTypes_e type)
        {
            int errors = 0;
            int warnings = 0;
            IModelDoc2 doc = app.OpenDoc6(path, (int)type, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_ReadOnly),
                "", ref errors, ref warnings);
            Sw.Require(doc != null && errors == 0, "Could not open " + path + " (errors " + errors + ", warnings " + warnings + ").");
            if (warnings != 0)
            {
                Log.Warn(Path.GetFileName(path) + " opened with warnings " + warnings);
            }
            return doc;
        }

        /// <summary>A file of the SOLIDWORKS data, in the folders of a file-location option, preferring the
        /// folder of the current language (lang\&lt;language&gt;).</summary>
        private static string FindFile(ISldWorks app, swUserPreferenceStringValue_e location, string subFolder, string file)
        {
            string language = app.GetCurrentLanguage();
            string[] folders = (app.GetUserPreferenceStringValue((int)location) ?? "").Split(';').Where(f => f.Length > 0).ToArray();
            List<string> candidates = new List<string>();
            foreach (string folder in folders)
            {
                // ...\lang\<language>[\sheetformat]: try the current language first, then the folder as it is.
                string trimmed = folder.TrimEnd('\\');
                string langRoot = subFolder != null ? Path.GetDirectoryName(Path.GetDirectoryName(trimmed)) : Path.GetDirectoryName(trimmed);
                if (langRoot != null && Path.GetFileName(langRoot).Equals("lang", StringComparison.OrdinalIgnoreCase))
                {
                    candidates.Add(subFolder != null ? Path.Combine(langRoot, language, subFolder, file) : Path.Combine(langRoot, language, file));
                }
                candidates.Add(Path.Combine(trimmed, file));
            }
            string found = candidates.FirstOrDefault(File.Exists);
            Sw.Require(found != null, "\"" + file + "\" not found in " + string.Join("; ", folders) + ".");
            return found;
        }

        /// <summary>Each sheet of the saved drawing as a PNG, to look at it without SOLIDWORKS. Documents already open
        /// stay open; the drawing is closed only if this run opened it.</summary>
        /// <summary>Opens each model, makes the configuration active, saves and closes it.</summary>
        private static void ActiveConfiguration(ISldWorks app, Design build, string configuration)
        {
            foreach (var (file, type) in new[] { (Design.Bolt, swDocumentTypes_e.swDocPART), (Design.Nut, swDocumentTypes_e.swDocPART),
                (Design.Assembly, swDocumentTypes_e.swDocASSEMBLY) })
            {
                int errors = 0;
                int warnings = 0;
                IModelDoc2 doc = app.OpenDoc6(build.PathOf(file), (int)type, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref errors, ref warnings);
                Sw.Require(doc != null && errors == 0, "Could not open " + file + " (errors " + errors + ").");
                ModelledThread.Activate(doc, configuration);
                doc.EditRebuild3();
                Sw.Save(doc);
                Sw.Close(app, doc);
            }
            Sw.Require(app.GetDocumentCount() == 0, app.GetDocumentCount() + " documents are still open after setting " + configuration + ".");
            Log.Info("models saved with " + configuration + " active");
        }

        /// <summary>Read only: lists the annotations of each view of the drawing, with their attachment state.</summary>
        private static void Inspect(ISldWorks app, string drawingPath)
        {
            Sw.Require(app.GetDocumentCount() == 0, "Close every document in SOLIDWORKS first.");
            IModelDoc2 doc = Open(app, drawingPath, swDocumentTypes_e.swDocDRAWING);
            try
            {
                foreach (object[] sheetViews in Sw.Items<object[]>(((IDrawingDoc)doc).GetViews()))
                {
                    foreach (IView view in sheetViews.Cast<IView>().Skip(1))
                    {
                        Log.Info(view.GetName2() + " (" + view.ReferencedConfiguration + ")");
                        foreach (IAnnotation a in Sw.Items<IAnnotation>(view.GetAnnotations()))
                        {
                            Log.Info("   " + (swAnnotationType_e)a.GetType() + " \"" + a.GetName() + "\"" + (a.IsDangling() ? " DANGLING" : "")
                                + (a.GetSpecificAnnotation() is INote n ? " \"" + n.GetText() + "\"" : "")
                                + ", attached to " + (a.GetAttachedEntityTypes() is int[] t ? string.Join(",", t) : string.Join(",", Sw.Items<object>(a.GetAttachedEntityTypes()))));
                        }
                    }
                }
            }
            finally
            {
                app.CloseDoc(doc.GetTitle());
            }
        }

        private static void SheetImages(ISldWorks app, string drawingPath, string folder)
        {
            Directory.CreateDirectory(folder);
            int errors = 0;
            int warnings = 0;
            bool wasOpen = app.GetOpenDocumentByName(drawingPath) != null;
            IModelDoc2 doc = app.OpenDoc6(drawingPath, (int)swDocumentTypes_e.swDocDRAWING,
                (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_ReadOnly), "", ref errors, ref warnings);
            Sw.Require(doc != null, "Could not open " + drawingPath + " (errors " + errors + ").");
            IDrawingDoc drawing = (IDrawingDoc)doc;
            string activeSheet = ((ISheet)drawing.GetCurrentSheet()).GetName();
            string[] sheets = Sw.Items<string>(drawing.GetSheetNames());
            // Print capture at 150 dpi on the sheet size; the user's export options are restored afterwards.
            int capture = app.GetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swTiffScreenOrPrintCapture);
            int dpi = app.GetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swTiffPrintDPI);
            bool sheetSize = app.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swTiffPrintUseSheetSize);
            app.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swTiffScreenOrPrintCapture, 1);
            app.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swTiffPrintDPI, 150);
            app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swTiffPrintUseSheetSize, true);
            try
            {
            for (int i = 0; i < sheets.Length; i++)
            {
                Sw.Require(drawing.ActivateSheet(sheets[i]), "Could not activate " + sheets[i] + ".");
                doc.ViewZoomtofit2();
                string path = Path.Combine(folder, "sheet" + (i + 1) + ".png");
                bool ok = doc.Extension.SaveAs3(path, (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                    (int)(swSaveAsOptions_e.swSaveAsOptions_Silent | swSaveAsOptions_e.swSaveAsOptions_Copy), null, null, ref errors, ref warnings);
                Sw.Require(ok && File.Exists(path), "Could not save " + path + " (errors " + errors + ").");
                Log.Info("saved " + path);
            }
            }
            finally
            {
                app.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swTiffScreenOrPrintCapture, capture);
                app.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swTiffPrintDPI, dpi);
                app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swTiffPrintUseSheetSize, sheetSize);
            }
            if (wasOpen)
            {
                drawing.ActivateSheet(activeSheet);
            }
            else
            {
                app.CloseDoc(doc.GetTitle());
            }
        }

        /// <summary>What the title block of the sheet format reads: the $PRP links of its notes.</summary>
        private static void Probe(ISldWorks app, string sheetFormat)
        {
            foreach (var t in new[] { swUserPreferenceStringValue_e.swDefaultTemplatePart, swUserPreferenceStringValue_e.swDefaultTemplateAssembly, swUserPreferenceStringValue_e.swDefaultTemplateDrawing })
            {
                Log.Info(t + ": " + app.GetUserPreferenceStringValue((int)t));
            }
            IModelDoc2 doc = (IModelDoc2)app.NewDocument(app.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplateDrawing),
                (int)swDwgPaperSizes_e.swDwgPaperA3size, 0.42, 0.297);
            IDrawingDoc drawing = (IDrawingDoc)doc;
            ISheet sheet = (ISheet)drawing.GetCurrentSheet();
            Sw.Require(drawing.SetupSheet5(sheet.GetName(), (int)swDwgPaperSizes_e.swDwgPaperA3size, (int)swDwgTemplates_e.swDwgTemplateCustom,
                1, 1, true, sheetFormat, 0.42, 0.297, "", true), "SetupSheet5 failed.");
            Log.Info("sheet \"" + sheet.GetName() + "\", properties of the drawing template: "
                + string.Join(", ", Sw.Items<string>(Sw.FileProperties(doc).GetNames())));
            foreach (object[] sheetViews in Sw.Items<object[]>(drawing.GetViews()))
            {
                IView sheetView = (IView)sheetViews[0];
                foreach (IAnnotation a in Sw.Items<IAnnotation>(sheetView.GetAnnotations()))
                {
                    if (a.GetSpecificAnnotation() is INote note)
                    {
                        double[] p = (double[])a.GetPosition();
                        Log.Info("note owner " + a.OwnerType + " at " + Sw.M(p[0]) + "," + Sw.M(p[1]) + ": \"" + note.PropertyLinkedText + "\"");
                    }
                }
            }
            app.CloseDoc(doc.GetTitle());
        }
    }
}
