using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace BoltDemo
{
    /// <summary>
    /// 3-sheet A3 drawing, scale 2:1, first angle, French ISO title block:
    /// 1 assembly (top view, section A-A, isometric, BOM, balloons, fit note),
    /// 2 bolt (front, top, isometric; toleranced dimensions, product tolerances ISO 4759-1 grade A),
    /// 3 wing nut (top, section B-B, isometric; toleranced dimensions, datum B, perpendicularity).
    /// </summary>
    internal sealed class BoltDrawing
    {
        private const double Width = 0.420;
        private const double Height = 0.297;
        private const string Sheet1 = "Ensemble";
        private const string Sheet2 = "Vis M10";
        private const string Sheet3 = "Ecrou papillon";

        private static readonly string[] FrontNames = { "*Face", "*Front" };
        private static readonly string[] TopNames = { "*Dessus", "*Top" };
        private static readonly string[] IsoNames = { "*Isométrique", "*Isometric" };

        private readonly ISldWorks _app;
        private readonly Design _design;
        private readonly string _sheetFormat;
        private readonly string _bomTemplate;
        private IModelDoc2 _doc;
        private IDrawingDoc _drawing;
        private DrawingTools _tools;

        public BoltDrawing(ISldWorks app, Design design, string sheetFormat, string bomTemplate)
        {
            _app = app;
            _design = design;
            _sheetFormat = sheetFormat;
            _bomTemplate = bomTemplate;
        }

        public void Build()
        {
            Log.Step("Drawing " + Design.Drawing);
            int errors = 0;
            int warnings = 0;
            IModelDoc2 assembly = _app.OpenDoc6(_design.PathOf(Design.Assembly), (int)swDocumentTypes_e.swDocASSEMBLY,
                (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref errors, ref warnings);
            Sw.Require(assembly != null, "Could not open the assembly (errors " + errors + ").");

            string template = _app.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplateDrawing);
            _doc = (IModelDoc2)_app.NewDocument(template, (int)swDwgPaperSizes_e.swDwgPaperA3size, Width, Height);
            Sw.Require(_doc != null, "ISldWorks.NewDocument failed for the drawing template " + template + ".");
            _drawing = (IDrawingDoc)_doc;
            _tools = new DrawingTools(_doc, (IMathUtility)_app.GetMathUtility());
            // Threads as ISO 6410: cosmetic threads shown in every view, sections included, high quality (the visible
            // and hidden parts follow the geometry), thin continuous lines.
            IModelDocExtension options = _doc.Extension;
            Sw.Require(options.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDisplayCosmeticThreads, (int)swUserPreferenceOption_e.swDetailingNoOptionSpecified, true)
                && options.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDetailingCThreadDisplayHighQuality, (int)swUserPreferenceOption_e.swDetailingNoOptionSpecified, true)
                && options.SetUserPreferenceInteger((int)swUserPreferenceIntegerValue_e.swLineFontCosmeticThreadStyle, (int)swUserPreferenceOption_e.swDetailingNoOptionSpecified, (int)swLineStyles_e.swLineCONTINUOUS)
                && options.SetUserPreferenceInteger((int)swUserPreferenceIntegerValue_e.swLineFontCosmeticThreadThickness, (int)swUserPreferenceOption_e.swDetailingNoOptionSpecified, (int)swLineWeights_e.swLW_THIN),
                "Could not set the cosmetic thread display of the drawing.");
            Log.Fact("cosmetic threads: shown " + options.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDisplayCosmeticThreads, 0)
                + ", high quality " + options.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDetailingCThreadDisplayHighQuality, 0)
                + ", line style " + (swLineStyles_e)options.GetUserPreferenceInteger((int)swUserPreferenceIntegerValue_e.swLineFontCosmeticThreadStyle, 0)
                + ", thickness " + (swLineWeights_e)options.GetUserPreferenceInteger((int)swUserPreferenceIntegerValue_e.swLineFontCosmeticThreadThickness, 0));

            ISheet sheet = (ISheet)_drawing.GetCurrentSheet();
            Sw.Require(_drawing.SetupSheet5(sheet.GetName(), (int)swDwgPaperSizes_e.swDwgPaperA3size, (int)swDwgTemplates_e.swDwgTemplateCustom,
                2, 1, true, _sheetFormat, Width, Height, "", true), "IDrawingDoc.SetupSheet5 failed.");
            sheet.SetName(Sheet1);
            SetDrawingProperties();

            AssemblySheet();
            NewSheet(Sheet2);
            BoltSheet();
            NewSheet(Sheet3);
            NutSheet();

            foreach (string name in new[] { Sheet1, Sheet2, Sheet3 })
            {
                Sw.Require(_drawing.ActivateSheet(name), "Could not activate the sheet " + name + ".");
                EditTitleBlock(name);
            }
            Sw.Require(_drawing.ActivateSheet(Sheet1), "Could not activate " + Sheet1 + ".");
            _doc.ForceRebuild3(false);
            Sw.SaveAs(_doc, _design.PathOf(Design.Drawing));
            Describe();
            ExportPdf();
            Sw.Close(_app, _doc);
            _app.CloseAllDocuments(true);
        }

        private void NewSheet(string name)
        {
            Sw.Require(_drawing.NewSheet4(name, (int)swDwgPaperSizes_e.swDwgPaperA3size, (int)swDwgTemplates_e.swDwgTemplateCustom,
                2, 1, true, _sheetFormat, Width, Height, "", 0, 0, 0, 0, 0, 0), "IDrawingDoc.NewSheet4 failed for " + name + ".");
            Sw.Require(_drawing.ActivateSheet(name), "Could not activate the sheet " + name + ".");
        }

        private void SetDrawingProperties()
        {
            Sw.SetProperty(_doc, "DrawnBy", "S. Boumedj");
            Sw.SetProperty(_doc, "DrawnDate", "05/12/2026");
            Sw.SetProperty(_doc, "CheckedBy", "À valider");
            Sw.SetProperty(_doc, "EngineeringApproval", "Pour validation");
            Sw.SetProperty(_doc, "Revision", "A");
            Sw.SetProperty(_doc, "COMPANYNAME", "Bureau d'études");
        }

        // ---------------------------------------------------------------- sheet 1

        private void AssemblySheet()
        {
            Log.Step("Sheet " + Sheet1 + ": assembly");
            string path = _design.PathOf(Design.Assembly);
            IView top = View(path, TopNames, 95, 80);
            PropertyView(top);
            IView section = Section(top, "A", 95, 205);
            IView iso = View(path, IsoNames, 330, 222);
            Shaded(iso);
            // Top view: seen from the head, the threads are hidden (not drawn, ISO 6410); the section must show them.
            foreach (IView view in new[] { top, iso })
            {
                _tools.CosmeticThreads(view);
            }
            foreach (IView view in new[] { section })
            {
                Sw.Require(_tools.CosmeticThreads(view) > 0, view.GetName2() + " shows no cosmetic thread.");
            }

            List<ViewEdge> edges = _tools.VisibleEdges(section);
            Log.Info("section A-A: " + edges.Count + " visible edges");
            double[] o = DrawingTools.Outline(section);
            // In a section view the visible edges are the cut edges, in the plane z = 0.
            ViewEdge headTop = DrawingTools.HorizontalLine(edges, Design.Bolt, Design.HeadHeight, 0, "the top of the bolt head");
            ViewEdge tip = DrawingTools.HorizontalLine(edges, Design.Bolt, -Design.Length, 0, "the bolt tip");
            ViewEdge boltBearing = DrawingTools.HorizontalLine(edges, Design.Bolt, 0, 8, "the bolt bearing face");
            ViewEdge nutBearing = DrawingTools.HorizontalLine(edges, Design.Nut, 0, 8, "the nut bearing face");

            double yMid = (_tools.ToSheet(section, 0, Design.HeadHeight, 0)[1] + _tools.ToSheet(section, 0, -Design.Length, 0)[1]) / 2;
            IDisplayDimension overall = _tools.Dimension(section, new[] { headTop, tip }, 'V', o[0] - 16, yMid, Design.HeadHeight + Design.Length, "overall length");
            overall.ShowParenthesis = true;
            double yGap = _tools.ToSheet(section, 0, -Design.NutOffset / 2, 0)[1];
            IDisplayDimension gap = _tools.Dimension(section, new[] { boltBearing, nutBearing }, 'V', o[0] - 6, yGap, Design.NutOffset, "bolt to nut bearing faces");
            gap.ShowParenthesis = true;
            Log.Fact("reference dimensions (" + Sw.F(Design.HeadHeight + Design.Length) + ") and (" + Sw.F(Design.NutOffset) + ")");

            IBomTableAnnotation bom = Bom(top);
            Balloon(section, boltBearing, o[2] + 14, _tools.ToSheet(section, 0, 6, 0)[1]);
            ViewEdge wing = DrawingTools.HorizontalLine(edges, Design.Nut, -Design.NutHeight, 15, "the bottom of a wing");
            Balloon(section, wing, o[2] + 14, _tools.ToSheet(section, 0, -Design.NutOffset - 14, 0)[1]);

            _tools.Note("TOLÉRANCES GÉNÉRALES : ISO 2768-mK." + NL + "Arêtes cassées 0,2 max. Cotes en mm." + NL + "Plan d'ensemble - Pour validation.", 232, 152);
            _tools.Note("AJUSTEMENT DU FILETAGE : M10x1,5 - 6H/6g (ISO 965-1)" + NL
                + "Écrou 6H : D2 = 9,026 / 9,206 - D1 = 8,376 / 8,676 - D >= 10,000" + NL
                + "Vis 6g : d2 = 8,994 / 8,862 - d = 9,968 / 9,732 (es = -0,032)" + NL
                + "Jeu sur flancs : mini 0,032 - maxi 0,344" + NL
                + "Montage glissant à la main, sans serrage.", 26, 44);
        }

        // ---------------------------------------------------------------- sheet 2

        private void BoltSheet()
        {
            Log.Step("Sheet " + Sheet2 + ": bolt");
            string path = _design.PathOf(Design.Bolt);
            IView front = View(path, FrontNames, 110, 182);
            PropertyView(front);
            IView top = View(path, TopNames, 110, 72);
            IView iso = View(path, IsoNames, 330, 222);
            Shaded(iso);
            _tools.CosmeticThreads(top);   // seen from the head: the thread is hidden, as ISO 6410 leaves it

            List<ViewEdge> f = _tools.VisibleEdges(front);
            Log.Info("front view: " + f.Count + " visible edges");
            double[] o = DrawingTools.Outline(front);
            ViewEdge headTop = DrawingTools.CircleEdge(f, null, Design.HeadHeight, Design.HeadChamferStart / 2, "the top of the head");
            ViewEdge bearing = DrawingTools.CircleEdge(f, null, 0, Design.FlangeDiameter / 2, "the bearing face");
            ViewEdge tip = DrawingTools.CircleEdge(f, null, -Design.Length, Design.D / 2 - Design.TipChamfer, "the tip");
            ViewEdge flangeTop = DrawingTools.CircleEdge(f, null, Design.FlangeThickness, Design.FlangeDiameter / 2 - Design.FlangeRimFillet, "the flange top");

            Func<double, double> y = v => _tools.ToSheet(front, 0, v, 0)[1];
            IDisplayDimension length = _tools.Dimension(front, new[] { bearing, tip }, 'V', o[2] + 12, y(-Design.Length / 2), Design.Length, "length 40");
            _tools.Fit(length, "js15", false, -0.5, 0.5);
            IDisplayDimension head = _tools.Dimension(front, new[] { headTop, bearing }, 'V', o[2] + 12, y(Design.HeadHeight / 2), Design.HeadHeight, "head height");
            _tools.Limit(head, max: true);
            IDisplayDimension flange = _tools.Dimension(front, new[] { flangeTop, bearing }, 'V', o[0] - 10, y(1), Design.FlangeThickness, "flange thickness");
            _tools.Limit(flange, max: false);
            // Thread M10: the callout of the cosmetic thread, inserted from the model (no diameter symbol), below the view;
            // otherwise a note with a leader on the start of the thread.
            double r = Design.D / 2;
            ViewEdge threadStart = DrawingTools.CircleEdge(f, null, -Design.Length + Design.TipChamfer, r, "the start of the thread");
            _tools.ThreadCallout(front, "M10x1,5 - 6g", (o[0] + o[2]) / 2, o[1] - 10, threadStart, "M10×1,5 – 6g");

            List<ViewEdge> t = _tools.VisibleEdges(top);
            Log.Info("top view: " + t.Count + " visible edges");
            double[] ot = DrawingTools.Outline(top);
            ViewEdge rim = DrawingTools.CircleEdge(t, null, Design.FlangeThickness - Design.FlangeRimFillet, Design.FlangeDiameter / 2, "the flange rim");
            IDisplayDimension diameter = _tools.Dimension(top, new[] { rim }, 'D', ot[2] + 14, ot[3] + 4, Design.FlangeDiameter, "flange diameter");
            _tools.Limit(diameter, max: true);
            double half = Design.AcrossFlats / 2;
            // The chamfer curves on the flats (two halves per flat), in the planes z = +/-7.5.
            Func<ViewEdge, bool> flat(double z) => e => Sw.Near(e.A[2], z, 1e-3) && Sw.Near(e.B[2], z, 1e-3) && Math.Abs(e.A[0] - e.B[0]) > 1;
            ViewEdge flat1 = DrawingTools.LineEdge(t, null, flat(half), "a hexagon flat");
            ViewEdge flat2 = DrawingTools.LineEdge(t, null, flat(-half), "the opposite hexagon flat");
            IDisplayDimension acrossFlats = _tools.Dimension(top, new[] { flat1, flat2 }, 'V', ot[0] - 10, (ot[1] + ot[3]) / 2, Design.AcrossFlats, "across flats");
            _tools.Fit(acrossFlats, "h13", false, -0.27, 0);

            _tools.Note("TOLÉRANCES GÉNÉRALES : ISO 4759-1 grade A, sinon ISO 2768-mK.", 232, 150);
            _tools.Note("1. Vis ISO 4162 M10x40, classe de qualité 8.8 (ISO 898-1)." + NL
                + "2. Filetage M10x1,5 - 6g, b = 26 min ; bout chanfreiné ISO 4753 ;" + NL
                + "    filets incomplets <= 2,5P." + NL
                + "3. Congé sous tête R0,6 (r min 0,4, ISO 885)." + NL
                + "4. Chanfrein 30° depuis Ø15 ; congés R0,4 hexagone / embase" + NL
                + "    et R0,5 bord d'embase." + NL
                + "5. Tolérances de produit ISO 4759-1 grade A." + NL
                + "6. Revêtement Fe/Zn 8 (ISO 4042), sans Cr VI.", 232, 140);
        }

        // ---------------------------------------------------------------- sheet 3

        private void NutSheet()
        {
            Log.Step("Sheet " + Sheet3 + ": wing nut");
            string path = _design.PathOf(Design.Nut);
            IView top = View(path, TopNames, 110, 72);
            PropertyView(top);
            IView section = Section(top, "B", 110, 200);
            IView iso = View(path, IsoNames, 330, 222);
            Shaded(iso);

            List<ViewEdge> t = _tools.VisibleEdges(top);
            Log.Info("top view: " + t.Count + " visible edges");
            double[] ot = DrawingTools.Outline(top);
            double span = Design.NutSpan / 2;
            Func<ViewEdge, bool> wingEnd(double x) => e => Sw.Near(e.A[0], x, 1e-3) && Sw.Near(e.B[0], x, 1e-3) && Sw.Near(e.A[1], e.B[1], 1e-3) && e.Length > 1;
            ViewEdge right = DrawingTools.LineEdge(t, null, wingEnd(span), "the right wing end");
            ViewEdge left = DrawingTools.LineEdge(t, null, wingEnd(-span), "the left wing end");
            IDisplayDimension spanDim = _tools.Dimension(top, new[] { right, left }, 'H', (ot[0] + ot[2]) / 2, ot[3] + 12, Design.NutSpan, "span");
            _tools.Fit(spanDim, "js16", false, -0.8, 0.8);
            ViewEdge hub = DrawingTools.CircleEdge(t, null, 0, Design.HubTopDiameter / 2, "the hub top");
            IDisplayDimension hubDim = _tools.Dimension(top, new[] { hub }, 'D', ot[0] + 8, ot[1] - 12, Design.HubTopDiameter, "hub diameter");
            _tools.Fit(hubDim, "h14", false, -0.52, 0);
            double w = Design.WingThickness / 2;
            Func<ViewEdge, bool> wingFace(double z) => e => Sw.Near(e.A[2], z, 1e-3) && Sw.Near(e.B[2], z, 1e-3) && e.A[0] > 9 && e.B[0] > 9
                && (Sw.Near(e.A[0], 13, 1e-3) || Sw.Near(e.B[0], 13, 1e-3));
            ViewEdge face1 = DrawingTools.LineEdge(t, null, wingFace(w), "a wing face");
            ViewEdge face2 = DrawingTools.LineEdge(t, null, wingFace(-w), "the other wing face");
            IDisplayDimension thickness = _tools.Dimension(top, new[] { face1, face2 }, 'V', ot[2] + 22, (ot[1] + ot[3]) / 2, Design.WingThickness, "wing thickness");
            _tools.Fit(thickness, "js15", false, -0.24, 0.24);

            List<ViewEdge> s = _tools.VisibleEdges(section);
            Log.Info("section B-B: " + s.Count + " visible edges");
            double[] os = DrawingTools.Outline(section);
            Func<double, double> y = v => _tools.ToSheet(section, 0, v, 0)[1];
            ViewEdge bearing = DrawingTools.HorizontalLine(s, null, 0, 7, "the bearing face");
            ViewEdge hubBottom = DrawingTools.HorizontalLine(s, null, -Design.HubHeight, 5.5, "the hub bottom");
            ViewEdge wingBottom = DrawingTools.HorizontalLine(s, null, -Design.NutHeight, 15, "the bottom of a wing");
            ViewEdge bore = DrawingTools.VerticalLine(s, null, -Design.InternalMinor / 2, -Design.HubHeight / 2, "the bore");
            IDisplayDimension height = _tools.Dimension(section, new[] { bearing, wingBottom }, 'V', os[2] + 12, y(-Design.NutHeight / 2), Design.NutHeight, "height");
            _tools.Fit(height, "js16", false, -0.65, 0.65);
            IDisplayDimension hubHeight = _tools.Dimension(section, new[] { bearing, hubBottom }, 'V', os[0] - 10, y(-Design.HubHeight / 2), Design.HubHeight, "hub height");
            _tools.Fit(hubHeight, "js15", false, -0.29, 0.29);
            _tools.ThreadCallout(section, "M10x1,5 - 6H", os[0] - 8, os[3] + 16, bore, "M10×1,5 – 6H");
            _tools.DatumOnEdge(section, bore, "B", (os[0] + os[2]) / 2 + 6, os[3] + 14);
            _tools.Gtol(section, bearing, "<IGTOL-PERP>", "0,2", "B", os[2] + 6, os[3] + 14);

            _tools.Note("TOLÉRANCES GÉNÉRALES : ISO 2768-cK (pièce brute).", 232, 150);
            _tools.Note("1. Écrou papillon type DIN 315, M10." + NL
                + "2. Taraudage M10x1,5 - 6H débouchant." + NL
                + "3. Moyeu Ø20 h14 / Ø17 h14 ; ailes ép. 4, arrondis R3." + NL
                + "4. Tolérances générales ISO 2768-cK." + NL
                + "5. Revêtement Fe/Zn 8 (ISO 4042), sans Cr VI." + NL
                + "6. Ajustement 6H/6g avec la vis VM10-EP-001 : voir feuille 1.", 232, 140);
        }

        // ---------------------------------------------------------------- views

        private const string NL = "\r\n";

        /// <summary>The model of this view fills the $PRPSHEET fields of the title block (description, number, material...).</summary>
        private void PropertyView(IView view)
        {
            ISheet sheet = (ISheet)_drawing.GetCurrentSheet();
            // New sheets take their properties from the sheet named in the document properties: unlink this one first.
            sheet.SetProperties2((int)swDwgPaperSizes_e.swDwgPaperA3size, (int)swDwgTemplates_e.swDwgTemplateCustom, 2, 1, true, Width, Height, false);
            sheet.CustomPropertyView = view.GetName2();
            Sw.Require(sheet.CustomPropertyView == view.GetName2(), "The title block of " + sheet.GetName() + " follows \""
                + sheet.CustomPropertyView + "\", not " + view.GetName2() + ".");
        }

        /// <summary>Drawings show the threads as ISO 6410 simplified representation: the "Simplifiee" configuration. The
        /// models are saved with it active before the drawing is made, so that the views are created on it: switching a
        /// view's configuration afterwards left dangling
        /// center marks. Checked only, never switched.</summary>
        private static void Simplified(IView view)
        {
            Sw.Require(view.ReferencedConfiguration == ModelledThread.Simplified, view.GetName2() + " shows " + view.ReferencedConfiguration
                + ", not " + ModelledThread.Simplified + ".");
        }

        private IView View(string model, string[] names, double x, double y)
        {
            foreach (string name in names)
            {
                IView view = _drawing.CreateDrawViewFromModelView3(model, name, x * Sw.Mm, y * Sw.Mm, 0);
                if (view != null)
                {
                    Simplified(view);
                    view.SetDisplayMode4(false, (int)swDisplayMode_e.swHIDDEN, false, true, false);
                    double[] o = DrawingTools.Outline(view);
                    Log.Info("view \"" + view.GetName2() + "\" (" + name + "), outline " + Sw.F(o[0], "0") + ".." + Sw.F(o[2], "0") + " x " + Sw.F(o[1], "0") + ".." + Sw.F(o[3], "0") + " mm");
                    return view;
                }
            }
            throw new DemoException("Could not create a view from the model views " + string.Join(" / ", names) + ".");
        }

        private static void Shaded(IView view)
        {
            view.SetDisplayMode4(false, (int)swDisplayMode_e.swSHADED_EDGES, false, true, false);
        }

        /// <summary>Moves a view so that the centre of its outline is at (x, y) mm on the sheet.</summary>
        private void MoveTo(IView view, double x, double y)
        {
            Sw.Require(_drawing.ActivateSheet(((ISheet)_drawing.GetCurrentSheet()).GetName()), "Could not leave the active view.");
            for (int attempt = 0; attempt < 2; attempt++)
            {
                double[] o = DrawingTools.Outline(view);
                double[] position = (double[])view.Position;
                view.Position = new[] { position[0] + (x - (o[0] + o[2]) / 2) * Sw.Mm, position[1] + (y - (o[1] + o[3]) / 2) * Sw.Mm };
                _doc.EditRebuild3();
                o = DrawingTools.Outline(view);
                if (Math.Abs((o[0] + o[2]) / 2 - x) < 0.5 && Math.Abs((o[1] + o[3]) / 2 - y) < 0.5)
                {
                    return;
                }
                Log.Info(view.GetName2() + " did not move (outline centre " + Sw.F((o[0] + o[2]) / 2, "0") + ", " + Sw.F((o[1] + o[3]) / 2, "0")
                    + "): alignment removed");
                view.RemoveAlignment();
            }
            double[] last = DrawingTools.Outline(view);
            throw new DemoException(view.GetName2() + " stays centred at " + Sw.F((last[0] + last[2]) / 2, "0") + ", " + Sw.F((last[1] + last[3]) / 2, "0")
                + " instead of " + Sw.F(x, "0") + ", " + Sw.F(y, "0") + ".");
        }

        /// <summary>Full section through the axis (model plane z = 0), from a top view, head (+Y) up.</summary>
        private IView Section(IView parent, string label, double x, double y)
        {
            Sw.Require(_drawing.ActivateView(parent.GetName2()), "Could not activate " + parent.GetName2() + ".");
            _doc.ClearSelection2(true);
            IMathTransform toSketch = ((ISketch)parent.GetSketch()).ModelToSketchTransform;
            IMathUtility math = (IMathUtility)_app.GetMathUtility();
            double[] SketchPoint(double mx)
            {
                double[] sheet = _tools.ToSheet(parent, mx, 0, 0);
                IMathPoint p = (IMathPoint)math.CreatePoint(new[] { sheet[0] * Sw.Mm, sheet[1] * Sw.Mm, 0 });
                return (double[])((IMathPoint)p.MultiplyTransform(toSketch)).ArrayData;
            }
            double[] a = SketchPoint(-32);   // 8 mm past the wings (span 48), inside the frame at 2:1
            double[] b = SketchPoint(32);
            _doc.SketchManager.AddToDB = true;
            ISketchSegment line = _doc.SketchManager.CreateLine(a[0], a[1], 0, b[0], b[1], 0);
            _doc.SketchManager.AddToDB = false;
            Sw.Require(line != null, "The section line was not created in " + parent.GetName2() + ".");
            _doc.ClearSelection2(true);
            Sw.Require(line.Select4(false, null), "Could not select the section line.");
            IView section = _drawing.CreateSectionViewAt5(x * Sw.Mm, y * Sw.Mm, 0, label, 0, null, 0);
            _doc.ClearSelection2(true);
            Sw.Require(section != null, "The section view " + label + "-" + label + " was not created.");
            Simplified(section);

            if (!HeadUp(section))
            {
                Log.Info("section " + label + "-" + label + " shows the axis downwards: cut direction reversed");
                ((IDrSection)section.GetSection())?.SetReversedCutDirection(true);
                _doc.EditRebuild3();
                if (!HeadUp(section))
                {
                    section.Angle = Math.PI;
                    _doc.EditRebuild3();
                }
            }
            Sw.Require(HeadUp(section), "The section view " + label + "-" + label + " is not upright.");
            MoveTo(section, x, y);
            double[] p0 = _tools.ToSheet(section, 0, 0, 0);
            double[] pz = _tools.ToSheet(section, 0, 0, 10);
            Sw.Require(Math.Abs(pz[0] - p0[0]) < 1e-6 && Math.Abs(pz[1] - p0[1]) < 1e-6, "The section " + label + " is not seen along the model Z axis.");
            double[] o = DrawingTools.Outline(section);
            Log.Fact("section " + label + "-" + label + ": \"" + section.GetName2() + "\", head up, seen along Z, outline "
                + Sw.F(o[0], "0") + ".." + Sw.F(o[2], "0") + " x " + Sw.F(o[1], "0") + ".." + Sw.F(o[3], "0") + " mm");
            return section;
        }

        private bool HeadUp(IView view)
        {
            double[] p0 = _tools.ToSheet(view, 0, 0, 0);
            double[] p1 = _tools.ToSheet(view, 0, 10, 0);
            return p1[1] - p0[1] > 1 && Math.Abs(p1[0] - p0[0]) < 1e-6;
        }

        // ---------------------------------------------------------------- BOM and balloons

        private IBomTableAnnotation Bom(IView view)
        {
            IBomTableAnnotation bom = view.InsertBomTable4(false, 0.410, 0.0735, (int)swBOMConfigurationAnchorType_e.swBOMConfigurationAnchor_BottomRight,
                (int)swBomType_e.swBomType_PartsOnly, view.ReferencedConfiguration, _bomTemplate, false, (int)swNumberingType_e.swNumberingType_None, false);
            Sw.Require(bom != null, "The BOM table was not created.");
            ITableAnnotation table = (ITableAnnotation)bom;
            if (table.InsertColumn2((int)swTableItemInsertPosition_e.swTableItemInsertPosition_Last, 0, "MATÉRIAU", (int)swInsertTableColumnWidthStyle_e.swInsertColumn_DefaultWidth))
            {
                int column = table.ColumnCount - 1;
                table.SetColumnType3(column, (int)swTableColumnTypes_e.swBomTableColumnType_CustomProperty, false, "Material");
                bom.SetColumnCustomProperty(column, "Material");
                table.SetColumnTitle(column, "MATÉRIAU");
            }
            else
            {
                Log.Warn("the material column was not added to the BOM");
            }
            // Part number column: the drawing number (PartNo) instead of the file name.
            if (table.SetColumnType3(1, (int)swTableColumnTypes_e.swBomTableColumnType_CustomProperty, false, "PartNo") == 0 || bom.SetColumnCustomProperty(1, "PartNo"))
            {
                table.SetColumnTitle(1, "N° DE PLAN");
            }
            // Widths (mm): item, number, description, quantity, material; the table stays anchored bottom right.
            double[] widths = { 18, 28, 44, 12, 60 };
            for (int c = 0; c < Math.Min(widths.Length, table.ColumnCount); c++)
            {
                table.SetColumnWidth(c, widths[c] * Sw.Mm, 0);
            }
            List<string> rows = new List<string>();
            for (int r = 0; r < table.RowCount; r++)
            {
                rows.Add(string.Join(" | ", Enumerable.Range(0, table.ColumnCount).Select(c => table.Text[r, c])));
            }
            Log.Fact("BOM: " + string.Join(" // ", rows));
            return bom;
        }

        private void Balloon(IView view, ViewEdge edge, double x, double y)
        {
            _doc.ClearSelection2(true);
            _tools.Select(view, edge, false);
            BalloonOptions options = _doc.Extension.CreateBalloonOptions();
            options.Style = (int)swBalloonStyle_e.swBS_Circular;
            options.Size = (int)swBalloonFit_e.swBF_2Chars;
            options.UpperTextContent = (int)swBalloonTextContent_e.swBalloonTextItemNumber;
            INote balloon = _doc.Extension.InsertBOMBalloon2(options);
            _doc.ClearSelection2(true);
            Sw.Require(balloon != null, "The balloon on " + edge.Part + " was not created.");
            ((IAnnotation)balloon.GetAnnotation()).SetPosition2(x * Sw.Mm, y * Sw.Mm, 0);
            Log.Fact("balloon \"" + balloon.GetText() + "\" on " + edge.Part);
        }

        // ---------------------------------------------------------------- title block

        /// <summary>Sheet number "n of 3" and the drawing number of the part shown (PartNo of the sheet's model)
        /// instead of the fixed "FEUILLE 1 SUR 1" and the file name of the format.</summary>
        private void EditTitleBlock(string sheet)
        {
            _drawing.EditTemplate();
            int changed = 0;
            IView sheetView = (IView)_drawing.GetFirstView();
            foreach (IAnnotation annotation in Sw.Items<IAnnotation>(sheetView.GetAnnotations()))
            {
                if (!(annotation.GetSpecificAnnotation() is INote note) || annotation.OwnerType != (int)swAnnotationOwner_e.swAnnotationOwner_DrawingTemplate)
                {
                    continue;
                }
                string text = note.PropertyLinkedText;
                if (text == "FEUILLE 1 SUR 1")
                {
                    changed += note.SetText("FEUILLE $PRP:\"SW-Current Sheet\" SUR $PRP:\"SW-Total Sheets\"") ? 1 : 0;
                }
                else if (text == "$PRP:\"SW-File Name\"")
                {
                    changed += note.SetText("$PRPSHEET:\"PartNo\"") ? 1 : 0;
                }
            }
            _drawing.EditSheet();
            Sw.Require(changed == 2, "Title block of " + sheet + ": " + changed + " of the 2 notes changed.");
        }

        private void Describe()
        {
            foreach (string name in new[] { Sheet1, Sheet2, Sheet3 })
            {
                _drawing.ActivateSheet(name);
                IView view = (IView)_drawing.GetFirstView();
                List<string> titleBlock = new List<string>();
                foreach (IAnnotation a in Sw.Items<IAnnotation>(view.GetAnnotations()))
                {
                    if (a.GetSpecificAnnotation() is INote n && a.OwnerType == (int)swAnnotationOwner_e.swAnnotationOwner_DrawingTemplate
                        && n.PropertyLinkedText.Contains("$PRP") && n.GetText().Trim().Length > 0)
                    {
                        titleBlock.Add(n.GetText().Replace("\r\n", " / "));
                    }
                }
                Log.Fact(name + " title block: " + string.Join(" ; ", titleBlock));
                int dims = 0, notes = 0, gtols = 0, datums = 0, dangling = 0;
                List<string> danglingNames = new List<string>();
                List<string> threads = new List<string>();
                view = (IView)view.GetNextView();
                while (view != null)
                {
                    dims += view.GetDimensionCount();
                    threads.Add(view.GetName2() + ": " + view.GetCThreadCount());
                    foreach (IAnnotation a in Sw.Items<IAnnotation>(view.GetAnnotations()))
                    {
                        switch ((swAnnotationType_e)a.GetType())
                        {
                            case swAnnotationType_e.swNote: notes++; break;
                            case swAnnotationType_e.swGTol: gtols++; break;
                            case swAnnotationType_e.swDatumTag: datums++; break;
                        }
                        if (a.IsDangling())
                        {
                            dangling++;
                            danglingNames.Add((swAnnotationType_e)a.GetType() + " \"" + a.GetName() + "\" in " + view.GetName2()
                                + (a.GetSpecificAnnotation() is INote dn ? " \"" + dn.GetText() + "\"" : ""));
                        }
                    }
                    view = (IView)view.GetNextView();
                }
                Log.Fact(name + ": " + dims + " dimensions, " + notes + " notes and balloons in views, " + gtols + " geometric tolerances, "
                    + datums + " datums, " + dangling + " dangling");
                Log.Fact(name + ": cosmetic threads per view: " + string.Join(", ", threads));
                Sw.Require(dangling == 0, name + " has " + dangling + " dangling annotations: " + string.Join("; ", danglingNames) + ".");
            }
            _drawing.ActivateSheet(Sheet1);
        }

        private void ExportPdf()
        {
            IExportPdfData pdf = (IExportPdfData)_app.GetExportFileData((int)swExportDataFileType_e.swExportPdfData);
            pdf.SetSheets((int)swExportDataSheetsToExport_e.swExportData_ExportAllSheets, null);
            pdf.ViewPdfAfterSaving = false;
            int errors = 0;
            int warnings = 0;
            string path = _design.PathOf(Design.Pdf);
            bool ok = _doc.Extension.SaveAs3(path, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                pdf, null, ref errors, ref warnings);
            Sw.Require(ok && errors == 0 && System.IO.File.Exists(path), "PDF export failed (errors " + errors + ").");
            Log.Info("exported " + path);
        }
    }
}
