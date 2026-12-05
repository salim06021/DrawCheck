using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace GenerateTestData
{
    /// <summary>
    /// Builds the 5 parts and 8 drawings of testdata/TEST_DRAWINGS.md in the running SOLIDWORKS.
    /// Usage: GenerateTestData [--overwrite]
    /// SOLIDWORKS must be running with no document open. Existing test files are kept unless --overwrite.
    /// Every step is read back through the API and printed; any unexpected result stops the run.
    /// </summary>
    internal static class Program
    {
        private const string SheetFormatFile = "a3 - iso.slddrt";

        [STAThread]
        private static int Main(string[] args)
        {
            bool overwrite = false;
            foreach (string arg in args)
            {
                if (arg == "--overwrite")
                {
                    overwrite = true;
                }
                else
                {
                    Console.Error.WriteLine("Usage: GenerateTestData [--overwrite]");
                    return 2;
                }
            }

            ISldWorks app = null;
            bool? inputDimValOnCreate = null;
            bool startedClean = false;
            try
            {
                string root = FindRepositoryRoot();
                string testdata = Path.Combine(root, "testdata");
                string models = Path.Combine(testdata, "models");

                try
                {
                    app = (ISldWorks)Marshal.GetActiveObject("SldWorks.Application");
                }
                catch (COMException)
                {
                    throw new GenerationException("SOLIDWORKS is not running. Start it, close every document, then run again.");
                }
                Log.Step("SOLIDWORKS " + app.RevisionNumber() + ", language \"" + app.GetCurrentLanguage() + "\"");
                Sw.Require(app.GetDocumentCount() == 0, "Close every document in SOLIDWORKS first (" + app.GetDocumentCount() + " open).");
                startedClean = true;

                Parts parts = new Parts(app, models);
                string sheetFormat = FindSheetFormat(app);
                Drawings drawings = new Drawings(app, testdata, parts, sheetFormat);

                List<string> targets = Parts.All.Select(parts.PathOf).Concat(Drawings.All.Select(drawings.PathOf)).ToList();
                List<string> existing = targets.Where(File.Exists).ToList();
                if (existing.Count > 0)
                {
                    Sw.Require(overwrite, "These files already exist (use --overwrite to replace them):" + System.Environment.NewLine + "  " + string.Join(System.Environment.NewLine + "  ", existing));
                    foreach (string file in existing)
                    {
                        File.Delete(file);
                        Log.Info("deleted the old " + file);
                    }
                }
                Directory.CreateDirectory(models);

                // No "modify dimension" box while dimensioning the sketches; restored at the end.
                inputDimValOnCreate = app.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate);
                app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, false);

                parts.BuildAll();
                drawings.BuildAll();

                Sw.Require(app.GetDocumentCount() == 0, app.GetDocumentCount() + " documents are still open at the end.");
                Log.Step("Done: " + targets.Count + " files written. Check them by eye (see testdata/TEST_DRAWINGS.md).");
                return 0;
            }
            catch (GenerationException ex)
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
                if (app != null && inputDimValOnCreate.HasValue)
                {
                    app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, inputDimValOnCreate.Value);
                }
            }
        }

        /// <summary>SOLIDWORKS had no document open at the start: close, without saving, what this run left open.</summary>
        private static void CloseAfterFailure(ISldWorks app, bool startedClean)
        {
            if (app != null && startedClean && app.GetDocumentCount() > 0)
            {
                Console.Error.WriteLine("Closing the " + app.GetDocumentCount() + " documents left open by this run, without saving.");
                app.CloseAllDocuments(true);
            }
        }

        /// <summary>The ISO A3 sheet format of the English install: its title block has no tolerance keyword
        /// (checked again on every sheet).</summary>
        private static string FindSheetFormat(ISldWorks app)
        {
            string formats = app.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swFileLocationsSheetFormat);
            Log.Info("sheet format folders: " + formats);
            string[] folders = (formats ?? "").Split(';').Where(f => f.Length > 0).ToArray();
            IEnumerable<string> candidates = folders.Where(f => f.IndexOf(@"\english\", StringComparison.OrdinalIgnoreCase) >= 0)
                .Concat(folders.Select(f => Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(f.TrimEnd('\\'))) ?? "", "english", "sheetformat")))
                .Select(f => Path.Combine(f, SheetFormatFile));
            string found = candidates.FirstOrDefault(File.Exists);
            Sw.Require(found != null, "\"" + SheetFormatFile + "\" not found in the English sheet format folder of SOLIDWORKS.");
            return found;
        }

        private static string FindRepositoryRoot()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppDomain.CurrentDomain.BaseDirectory })
            {
                DirectoryInfo dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "DrawCheck.sln")))
                    {
                        return dir.FullName;
                    }
                    dir = dir.Parent;
                }
            }
            throw new GenerationException("DrawCheck.sln not found above the current folder: run the tool from the repository.");
        }
    }
}
