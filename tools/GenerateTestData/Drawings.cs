using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace GenerateTestData
{
    internal enum TolerancePlace { Sheet, SheetFormat, None }

    internal sealed class DrawingSpec
    {
        public string File;
        public string Part;
        public bool RemoveDrawingProperties;
        public bool ModifyDimensions;
        public bool Dangling;
        public TolerancePlace Tolerance = TolerancePlace.Sheet;
        public bool SecondSheet;
    }

    /// <summary>The 8 drawings of TEST_DRAWINGS.md, in testdata.</summary>
    internal sealed class Drawings
    {
        public const string SheetNoteText = "GENERAL TOLERANCES ISO 2768-mK";
        public const string SheetFormatNoteText = "Tolérances générales : iso 2768-m";
        public const string HoleNoteText = "HOLE";

        // The keywords of drawcheck.config.json (R5): none may be in the sheet format.
        private static readonly string[] Keywords = { "ISO 2768", "ISO 22081", "GENERAL TOLERANCES", "TOLÉRANCES GÉNÉRALES" };

        public static readonly DrawingSpec[] All =
        {
            new DrawingSpec { File = "01_perfect.SLDDRW", Part = Parts.Plate },
            new DrawingSpec { File = "02_R1_missing_properties.SLDDRW", Part = Parts.NoProps, RemoveDrawingProperties = true },
            new DrawingSpec { File = "03_R2_modified_dimensions.SLDDRW", Part = Parts.Plate, ModifyDimensions = true },
            new DrawingSpec { File = "04_R3_dangling_annotations.SLDDRW", Part = Parts.Dangling, Dangling = true },
            new DrawingSpec { File = "05_R4_underdefined_sketch.SLDDRW", Part = Parts.Underdefined },
            new DrawingSpec { File = "06_R5_missing_tolerance_note.SLDDRW", Part = Parts.Plate, SecondSheet = true },
            new DrawingSpec { File = "07_R5_note_in_sheet_format.SLDDRW", Part = Parts.Plate, Tolerance = TolerancePlace.SheetFormat },
            new DrawingSpec { File = "08_all_errors.SLDDRW", Part = Parts.AllErrors, RemoveDrawingProperties = true, ModifyDimensions = true, Dangling = true, Tolerance = TolerancePlace.None },
        };

        // A3 landscape, ISO, first angle.
        private const double SheetWidth = 0.420;
        private const double SheetHeight = 0.297;

        private readonly ISldWorks _app;
        private readonly string _folder;
        private readonly Parts _parts;
        private readonly string _sheetFormat;
        private readonly string _template;

        public Drawings(ISldWorks app, string folder, Parts parts, string sheetFormat)
        {
            _app = app;
            _folder = folder;
            _parts = parts;
            _sheetFormat = sheetFormat;
            _template = app.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplateDrawing);
        }

        public string PathOf(DrawingSpec spec) => Path.Combine(_folder, spec.File);

        public void BuildAll()
        {
            Log.Step("Drawing template: " + _template);
            Log.Info("sheet format: " + _sheetFormat);
            foreach (DrawingSpec spec in All)
            {
                Build(spec);
            }

            // Read back from disk: what a reader of the saved files gets, not what was set in memory.
            foreach (DrawingSpec spec in All)
            {
                Log.Step("Saved " + spec.File + ", reopened read-only");
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        ReadBack(spec);
                        break;
                    }
                    catch (System.Runtime.InteropServices.COMException e) when (e.HResult == RpcDisconnected && attempt < ReadBackAttempts)
                    {
                        // Seen once on 08: an annotation object went stale while it was read (the files were
                        // already written). Close everything this pass opened and read the drawing again.
                        Log.Info("read-back interrupted (" + e.Message.Trim() + "), reading " + spec.File + " again");
                        _app.CloseAllDocuments(true);
                    }
                }
            }
        }

        private const int RpcDisconnected = unchecked((int)0x80010108);
        private const int ReadBackAttempts = 3;

        private void ReadBack(DrawingSpec spec)
        {
            int errors = 0;
            int warnings = 0;
            IModelDoc2 doc = _app.OpenDoc6(PathOf(spec), (int)swDocumentTypes_e.swDocDRAWING,
                (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_ReadOnly), "", ref errors, ref warnings);
            Sw.Require(doc != null, "Could not reopen " + spec.File + " (errors " + errors + ").");
            ICustomPropertyManager properties = Sw.FileProperties(doc);
            Log.Fact("drawing property " + Sw.DescribeProperty(properties, "DrawnBy") + "; " + Sw.DescribeProperty(properties, "Revision"));
            Describe(doc, (IDrawingDoc)doc);
            Sw.Close(_app, doc);
        }

        private void Build(DrawingSpec spec)
        {
            Log.Step("Drawing " + spec.File + " (part " + spec.Part + ")");
            string partPath = _parts.PathOf(spec.Part);
            IModelDoc2 doc = (IModelDoc2)_app.NewDocument(_template, (int)swDwgPaperSizes_e.swDwgPaperA3size, SheetWidth, SheetHeight);
            Sw.Require(doc != null, "ISldWorks.NewDocument failed for the drawing template " + _template + ".");
            IDrawingDoc drawing = (IDrawingDoc)doc;

            SetUpSheet1(drawing);
            CheckSheetFormatHasNoKeyword(drawing, "Sheet1");
            SetDrawingProperties(doc, spec.RemoveDrawingProperties);

            IView front = CreateView(drawing, partPath, new[] { "*Front", "*Face" }, 0.11, 0.20);
            CreateView(drawing, partPath, new[] { "*Top", "*Dessus" }, 0.11, 0.11);
            CreateView(drawing, partPath, new[] { "*Isometric", "*Isométrique" }, 0.30, 0.20);
            InsertModelDimensions(drawing);

            if (spec.ModifyDimensions)
            {
                ModifyDimensions(doc, drawing, front);
            }
            string[] danglingTargets = spec.Dangling ? AddDanglingCandidates(doc, front) : null;

            switch (spec.Tolerance)
            {
                case TolerancePlace.Sheet:
                    InsertToleranceNote(doc, drawing, SheetNoteText, inSheetFormat: false);
                    break;
                case TolerancePlace.SheetFormat:
                    InsertToleranceNote(doc, drawing, SheetFormatNoteText, inSheetFormat: true);
                    break;
            }

            if (spec.SecondSheet)
            {
                AddSheet2(drawing, partPath);
            }

            Sw.Require(drawing.ActivateSheet("Sheet1"), "Could not activate Sheet1.");
            Sw.SaveAs(doc, PathOf(spec), copy: false);
            Describe(doc, drawing);
            Sw.Close(_app, doc);

            if (spec.Dangling)
            {
                DeleteHole(partPath);
                MakeDangling(PathOf(spec), danglingTargets);
            }
        }

        private void SetUpSheet1(IDrawingDoc drawing)
        {
            ISheet sheet = (ISheet)drawing.GetCurrentSheet();
            string name = sheet.GetName();
            bool ok = drawing.SetupSheet5(name, (int)swDwgPaperSizes_e.swDwgPaperA3size, (int)swDwgTemplates_e.swDwgTemplateCustom,
                1, 1, true, _sheetFormat, SheetWidth, SheetHeight, "", true);
            Sw.Require(ok, "IDrawingDoc.SetupSheet5 failed.");
            if (name != "Sheet1")
            {
                sheet.SetName("Sheet1");
                Log.Info("sheet \"" + name + "\" renamed \"Sheet1\"");
            }
            sheet = (ISheet)drawing.GetCurrentSheet();
            Sw.Require(sheet.GetName() == "Sheet1", "The sheet is named \"" + sheet.GetName() + "\" after renaming.");
            Sw.Require(string.Equals(sheet.GetTemplateName(), _sheetFormat, StringComparison.OrdinalIgnoreCase),
                "The sheet format is \"" + sheet.GetTemplateName() + "\", expected " + _sheetFormat + ".");
        }

        private static void CheckSheetFormatHasNoKeyword(IDrawingDoc drawing, string sheetName)
        {
            int notes = 0;
            foreach (PlacedAnnotation a in Sw.Annotations(drawing).Where(a => a.Sheet == sheetName && a.Annotation.GetSpecificAnnotation() is INote))
            {
                notes++;
                string text = ((INote)a.Annotation.GetSpecificAnnotation()).GetText();
                string hit = Keywords.FirstOrDefault(k => Sw.Normalize(text).Contains(Sw.Normalize(k)));
                Sw.Require(hit == null, "The sheet format already contains the keyword \"" + hit + "\" in the note \"" + text + "\".");
            }
            Log.Fact(sheetName + ": " + notes + " notes in the sheet format, none contains a tolerance keyword");
        }

        private static void SetDrawingProperties(IModelDoc2 doc, bool remove)
        {
            ICustomPropertyManager properties = Sw.FileProperties(doc);
            string[] existing = Sw.Items<string>(properties.GetNames());
            if (existing.Length > 0)
            {
                Log.Fact("properties from the drawing template: " + string.Join(", ", existing));
            }
            if (remove)
            {
                Sw.DeleteProperty(properties, "DrawnBy");
                Sw.SetProperty(properties, "Revision", "");
            }
            else
            {
                Sw.SetProperty(properties, "DrawnBy", "JD");
                Sw.SetProperty(properties, "Revision", "A");
            }
            Log.Fact("drawing property " + Sw.DescribeProperty(properties, "DrawnBy"));
            Log.Fact("drawing property " + Sw.DescribeProperty(properties, "Revision"));
        }

        private static IView CreateView(IDrawingDoc drawing, string partPath, string[] names, double x, double y)
        {
            foreach (string name in names)
            {
                IView view = drawing.CreateDrawViewFromModelView3(partPath, name, x, y, 0);
                if (view != null)
                {
                    Log.Info("view \"" + view.GetName2() + "\" from model view " + name);
                    return view;
                }
            }
            throw new GenerationException("Could not create a view from the model views " + string.Join(" / ", names) + ".");
        }

        private static void InsertModelDimensions(IDrawingDoc drawing)
        {
            ((IModelDoc2)drawing).ClearSelection2(true);
            object inserted = drawing.InsertModelAnnotations3((int)swImportModelItemsSource_e.swImportModelItemsFromEntireModel,
                (int)swInsertAnnotation_e.swInsertDimensionsMarkedForDrawing, true, true, false, false);  // all views, eliminate duplicates
            int count = Sw.Items<object>(inserted).Length;
            List<PlacedAnnotation> dims = Sw.Annotations(drawing).Where(a => a.IsDimension).ToList();
            Log.Info("model items: " + count + " annotations returned, " + dims.Count + " dimensions in the views");
            foreach (PlacedAnnotation d in dims)
            {
                IDisplayDimension dim = (IDisplayDimension)d.Annotation.GetSpecificAnnotation();
                Log.Fact("  " + d.View + ": " + Sw.FullName(dim) + " = " + Sw.Mm(Sw.Value(dim)));
            }
            Sw.Require(dims.Any(d => Sw.FullName((IDisplayDimension)d.Annotation.GetSpecificAnnotation()).StartsWith("D1@" + Parts.Extrude + "@", StringComparison.Ordinal)),
                "The thickness (D1@" + Parts.Extrude + ") is in no view.");
        }

        private static IDisplayDimension FindDimension(IDrawingDoc drawing, string featureName, double value)
        {
            IDisplayDimension[] found = Sw.Annotations(drawing).Where(a => a.IsDimension)
                .Select(a => (IDisplayDimension)a.Annotation.GetSpecificAnnotation())
                .Where(d => Sw.FullName(d).Contains("@" + featureName + "@") && Sw.Near(Sw.Value(d), value)).ToArray();
            Sw.Require(found.Length == 1, "Expected 1 dimension " + Sw.Mm(value) + " of " + featureName + " in the drawing, found " + found.Length + ".");
            return found[0];
        }

        /// <summary>
        /// Dimension 100 with its value replaced by the typed text "100", and thickness overridden to 12.
        /// The text of a model dimension (D1@Sketch1) is saved in the part, not in the drawing: set from the
        /// drawing, it is lost unless the part is saved, and the part is shared with other drawings. So the
        /// model dimension 100 is removed from the drawing (the part keeps it) and replaced by a reference
        /// dimension of the bottom edge, whose text belongs to the drawing.
        /// </summary>
        private static void ModifyDimensions(IModelDoc2 doc, IDrawingDoc drawing, IView front)
        {
            IModelDoc2 model = front.ReferencedDocument;
            Sw.Require(model != null, "The front view has no loaded model.");
            IFeature sketch1 = Sw.Feature(model, Parts.Sketch1);
            int modelDimensions = Sw.DisplayDimensions(sketch1).Count;

            IDisplayDimension dim100 = FindDimension(drawing, Parts.Sketch1, Parts.Length);
            IAnnotation dim100Annotation = (IAnnotation)dim100.GetAnnotation();
            double[] position = (double[])dim100Annotation.GetPosition();
            string modelName = Sw.FullName(dim100);
            doc.ClearSelection2(true);
            Sw.Require(dim100Annotation.Select3(false, null), "Could not select dimension 100.");
            Sw.Require(doc.Extension.DeleteSelection2(0), "Could not delete dimension 100 from the drawing.");
            doc.ClearSelection2(true);
            Sw.Require(Sw.Annotations(drawing).Where(a => a.IsDimension).All(a => Sw.FullName((IDisplayDimension)a.Annotation.GetSpecificAnnotation()) != modelName),
                modelName + " is still in the drawing after deleting it.");
            Sw.Require(Sw.DisplayDimensions(sketch1).Count == modelDimensions, "Deleting dimension 100 from the drawing changed the part.");
            Log.Info("model dimension " + modelName + " removed from the drawing (the part keeps it)");

            IBody2 body = Sw.SolidBody((IPartDoc)model);
            double frontZ = ((double[])body.GetBodyBox())[5];
            IEdge bottom = Sw.LineEdge(Sw.Items<IEdge>(body.GetEdges()),
                (a, b) => Sw.Near(a[1], 0) && Sw.Near(b[1], 0) && Sw.Near(a[2], frontZ) && Sw.Near(b[2], frontZ), "the bottom edge of the front face");
            Sw.Require(front.SelectEntity(bottom, false), "Could not select the bottom edge in the front view.");
            IDisplayDimension reference = doc.AddDimension2(position[0], position[1], 0) as IDisplayDimension;
            doc.ClearSelection2(true);
            Sw.Require(reference != null, "The reference dimension 100 was not created.");
            double value = ((IDimension)reference.GetDimension2(0)).Value;
            Sw.Require(Sw.Near(value, 100, 1e-6), "The reference dimension measures " + value + " (drawing units), expected 100.");
            reference.SetText((int)swDimensionTextParts_e.swDimensionTextAll, "100");
            Sw.Require(!reference.ShowDimensionValue, "Dimension 100 still shows its value after SetText.");
            Log.Fact("reference dimension " + ((IAnnotation)reference.GetAnnotation()).GetName() + " on the bottom edge (" + value
                + " drawing units): value hidden, prefix \"" + reference.GetText((int)swDimensionTextParts_e.swDimensionTextPrefix) + "\"");

            IDisplayDimension thickness = FindDimension(drawing, Parts.Extrude, Parts.Thickness);
            Sw.Require(thickness.SetOverride(true, 0.012), "SetOverride failed on the thickness.");
            Sw.Require(thickness.GetOverride() && Sw.Near(thickness.GetOverrideValue(), 0.012),
                "The thickness override reads back as " + thickness.GetOverride() + " / " + thickness.GetOverrideValue() + ".");
            Log.Fact(Sw.FullName(thickness) + ": override on, value " + Sw.Mm(thickness.GetOverrideValue()) + " mm");
        }

        /// <summary>Reference dimension (hole edge to left edge) and note with a leader on the hole edge,
        /// in the front view. Returns their names as "view|annotation".</summary>
        private static string[] AddDanglingCandidates(IModelDoc2 doc, IView front)
        {
            IModelDoc2 model = front.ReferencedDocument;
            Sw.Require(model != null, "The front view has no loaded model.");
            IBody2 body = Sw.SolidBody((IPartDoc)model);
            double[] box = (double[])body.GetBodyBox();
            double frontZ = box[5];
            IEdge hole = Sw.CircleEdges(body).Where(c => Sw.Near(c.Item2[2], frontZ)).Select(c => c.Item1).Single();
            IEdge left = Sw.LineEdge(Sw.Items<IEdge>(body.GetEdges()),
                (a, b) => Sw.Near(a[0], 0) && Sw.Near(b[0], 0) && Sw.Near(a[2], frontZ) && Sw.Near(b[2], frontZ), "the left edge of the front face");

            double[] position = (double[])front.Position;
            string view = front.GetName2();

            doc.ClearSelection2(true);
            Sw.Require(front.SelectEntity(hole, false) && front.SelectEntity(left, true), "Could not select the hole edge and the left edge in the front view.");
            IDisplayDimension reference = doc.AddDimension2(position[0] - 0.04, position[1] + 0.05, 0) as IDisplayDimension;
            Sw.Require(reference != null, "The reference dimension was not created.");
            IAnnotation referenceAnnotation = (IAnnotation)reference.GetAnnotation();
            Log.Fact("reference dimension " + referenceAnnotation.GetName() + " = " + ((IDimension)reference.GetDimension2(0)).Value + " (drawing units), in " + view);

            doc.ClearSelection2(true);
            Sw.Require(front.SelectEntity(hole, false), "Could not select the hole edge in the front view.");
            INote note = doc.InsertNote(HoleNoteText) as INote;
            Sw.Require(note != null, "The note with a leader was not created.");
            IAnnotation noteAnnotation = (IAnnotation)note.GetAnnotation();
            noteAnnotation.SetPosition2(position[0] - 0.09, position[1] + 0.07, 0);
            doc.ClearSelection2(true);
            Sw.Require(noteAnnotation.GetLeaderCount() >= 1, "The note has no leader.");
            Log.Fact("note " + noteAnnotation.GetName() + " \"" + note.GetText() + "\", " + noteAnnotation.GetLeaderCount() + " leader(s), in " + view);

            List<PlacedAnnotation> all = Sw.Annotations((IDrawingDoc)doc);
            Sw.Require(!all.Any(a => a.Annotation.IsDangling()), "An annotation is already dangling before the hole is deleted.");
            return new[] { view + "|" + referenceAnnotation.GetName(), view + "|" + noteAnnotation.GetName() };
        }

        private static void InsertToleranceNote(IModelDoc2 doc, IDrawingDoc drawing, string text, bool inSheetFormat)
        {
            Sw.Require(drawing.ActivateSheet("Sheet1"), "Could not activate Sheet1.");
            doc.ClearSelection2(true);
            if (inSheetFormat)
            {
                drawing.EditTemplate();
            }
            INote note = doc.InsertNote(text) as INote;
            Sw.Require(note != null, "The tolerance note was not created.");
            IAnnotation annotation = (IAnnotation)note.GetAnnotation();
            annotation.SetPosition2(0.03, 0.06, 0);
            if (inSheetFormat)
            {
                drawing.EditSheet();
            }
            int expected = inSheetFormat ? (int)swAnnotationOwner_e.swAnnotationOwner_DrawingTemplate : (int)swAnnotationOwner_e.swAnnotationOwner_DrawingSheet;
            Sw.Require(annotation.OwnerType == expected, "The note \"" + text + "\" has owner type " + annotation.OwnerType + ", expected " + expected + ".");
            Sw.Require(annotation.GetLeaderCount() == 0, "The tolerance note has a leader.");
            Log.Fact("note \"" + note.GetText() + "\" " + (inSheetFormat ? "in the sheet format" : "on the sheet") + " of Sheet1");
        }

        private void AddSheet2(IDrawingDoc drawing, string partPath)
        {
            bool ok = drawing.NewSheet4("Sheet2", (int)swDwgPaperSizes_e.swDwgPaperA3size, (int)swDwgTemplates_e.swDwgTemplateCustom,
                1, 1, true, _sheetFormat, SheetWidth, SheetHeight, "", 0, 0, 0, 0, 0, 0);
            Sw.Require(ok, "IDrawingDoc.NewSheet4 failed.");
            Sw.Require(drawing.ActivateSheet("Sheet2"), "Could not activate Sheet2.");
            CheckSheetFormatHasNoKeyword(drawing, "Sheet2");
            CreateView(drawing, partPath, new[] { "*Front", "*Face" }, 0.15, 0.18);
        }

        private void DeleteHole(string partPath)
        {
            Log.Info("deleting " + Parts.Hole + " and its sketch in " + Path.GetFileName(partPath));
            IModelDoc2 part = Sw.Open(_app, partPath, swDocumentTypes_e.swDocPART);
            IFeature hole = Sw.Feature(part, Parts.Hole);
            Sw.Require(hole != null, Parts.Hole + " not found.");
            part.ClearSelection2(true);
            Sw.Require(hole.Select2(false, 0), "Could not select " + Parts.Hole + ".");
            Sw.Require(part.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed), "Could not delete " + Parts.Hole + ".");
            Sw.Require(Sw.Feature(part, Parts.Hole) == null && Sw.Feature(part, Parts.Sketch2) == null, Parts.Hole + " or " + Parts.Sketch2 + " still exists.");
            part.EditRebuild3();
            Sw.Require(Sw.Near(Sw.Volume(Sw.SolidBody((IPartDoc)part)), Parts.PlateVolume, 1e-10), "The plate volume is wrong after deleting the hole.");
            Log.Fact(Parts.Hole + " and " + Parts.Sketch2 + " deleted, volume back to " + (Parts.PlateVolume * 1e9).ToString("0") + " mm3");
            Sw.Save(part);
            Sw.Close(_app, part);
        }

        private void MakeDangling(string drawingPath, string[] targets)
        {
            Log.Info("reopening " + Path.GetFileName(drawingPath));
            IModelDoc2 doc = Sw.Open(_app, drawingPath, swDocumentTypes_e.swDocDRAWING);
            IDrawingDoc drawing = (IDrawingDoc)doc;
            doc.EditRebuild3();

            List<PlacedAnnotation> dangling = Sw.Annotations(drawing).Where(a => a.Annotation.IsDangling()).ToList();
            foreach (string target in targets)
            {
                Sw.Require(dangling.Any(a => Key(a) == target), "The annotation " + target.Replace("|", " / ") + " is not dangling after deleting the hole.");
            }
            foreach (PlacedAnnotation orphan in dangling.Where(a => !targets.Contains(Key(a))))
            {
                string description = orphan.Describe();
                doc.ClearSelection2(true);
                Sw.Require(orphan.Annotation.Select3(false, null), "Could not select the orphan " + description + ".");
                Sw.Require(doc.Extension.DeleteSelection2(0), "Could not delete the orphan " + description + ".");
                Log.Info("deleted orphan " + description);
            }
            doc.ClearSelection2(true);

            List<PlacedAnnotation> left = Sw.Annotations(drawing).Where(a => a.Annotation.IsDangling()).ToList();
            foreach (PlacedAnnotation a in left)
            {
                Log.Fact("dangling: " + a.Describe());
            }
            Sw.Require(left.Count == 2 && targets.All(t => left.Any(a => Key(a) == t)),
                "Expected exactly the 2 deliberate dangling annotations, found " + left.Count + ".");
            Sw.Save(doc);
            Describe(doc, drawing);
            Sw.Close(_app, doc);
        }

        private static string Key(PlacedAnnotation a) => a.View + "|" + a.Annotation.GetName();

        /// <summary>What the saved drawing contains, read back.</summary>
        private static void Describe(IModelDoc2 doc, IDrawingDoc drawing)
        {
            string[] sheets = Sw.Items<string>(drawing.GetSheetNames());
            Log.Fact("sheets: " + string.Join(", ", sheets));
            List<PlacedAnnotation> all = Sw.Annotations(drawing);
            foreach (string sheet in sheets)
            {
                List<PlacedAnnotation> onSheet = all.Where(a => a.Sheet == sheet).ToList();
                int dims = onSheet.Count(a => a.IsDimension);
                int dangling = onSheet.Count(a => a.Annotation.IsDangling());
                List<string> notes = onSheet.Where(a => a.Annotation.GetType() == (int)swAnnotationType_e.swNote
                        && a.Annotation.OwnerType != (int)swAnnotationOwner_e.swAnnotationOwner_DrawingTemplate)
                    .Select(a => "\"" + ((INote)a.Annotation.GetSpecificAnnotation()).GetText() + "\"").ToList();
                List<string> formatNotes = onSheet.Where(a => a.Annotation.GetType() == (int)swAnnotationType_e.swNote
                        && a.Annotation.OwnerType == (int)swAnnotationOwner_e.swAnnotationOwner_DrawingTemplate)
                    .Select(a => ((INote)a.Annotation.GetSpecificAnnotation()).GetText())
                    .Where(t => Keywords.Any(k => Sw.Normalize(t).Contains(Sw.Normalize(k)))).Select(t => "\"" + t + "\"").ToList();
                Log.Fact(sheet + ": " + dims + " dimensions, " + dangling + " dangling, notes outside the sheet format: "
                    + (notes.Count == 0 ? "none" : string.Join(", ", notes))
                    + (formatNotes.Count == 0 ? "" : "; tolerance notes in the sheet format: " + string.Join(", ", formatNotes)));
            }
            foreach (PlacedAnnotation a in all.Where(a => a.IsDimension))
            {
                IDisplayDimension dim = (IDisplayDimension)a.Annotation.GetSpecificAnnotation();
                if (!dim.ShowDimensionValue || dim.GetOverride())
                {
                    Log.Fact("modified dimension " + a.Annotation.GetName() + " (" + a.Sheet + " / " + a.View + "): value shown " + dim.ShowDimensionValue
                        + ", prefix \"" + dim.GetText((int)swDimensionTextParts_e.swDimensionTextPrefix) + "\""
                        + ", override " + dim.GetOverride() + (dim.GetOverride() ? " " + Sw.Mm(dim.GetOverrideValue()) + " mm" : ""));
                }
            }
            foreach (PlacedAnnotation a in all.Where(a => a.Annotation.IsDangling()))
            {
                Log.Fact("dangling " + a.Describe());
            }
            Log.Fact("save flag: " + doc.GetSaveFlag());
        }
    }
}
