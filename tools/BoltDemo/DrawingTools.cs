using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace BoltDemo
{
    /// <summary>An edge visible in a drawing view, with its geometry in the coordinates of its part (mm).</summary>
    internal sealed class ViewEdge
    {
        public IEntity Entity;
        public IComponent2 Component;   // null in a part view
        public bool IsCircle;
        public double[] Circle;         // centre x, y, z, radius
        public double[] A, B;           // ends of a straight edge
        public string Part;             // file name of the part

        public double Length => A == null ? 0 : Math.Sqrt(Math.Pow(A[0] - B[0], 2) + Math.Pow(A[1] - B[1], 2) + Math.Pow(A[2] - B[2], 2));

        public string Describe() => IsCircle
            ? "circle r" + Sw.F(Circle[3]) + " at y " + Sw.F(Circle[1])
            : "line (" + string.Join(", ", A.Select(v => Sw.F(v))) + ") - (" + string.Join(", ", B.Select(v => Sw.F(v))) + ")";
    }

    /// <summary>Drawing helpers: model to sheet coordinates, visible edges, dimensions, tolerances and annotations.
    /// Positions on the sheet are given in millimetres.</summary>
    internal sealed class DrawingTools
    {
        private readonly IModelDoc2 _doc;
        private readonly IMathUtility _math;

        public DrawingTools(IModelDoc2 doc, IMathUtility math)
        {
            _doc = doc;
            _math = math;
        }

        // ---- coordinates ----

        /// <summary>Model point (mm) to sheet point (mm).</summary>
        public double[] ToSheet(IView view, double x, double y, double z)
        {
            IMathPoint p = (IMathPoint)_math.CreatePoint(new[] { x * Sw.Mm, y * Sw.Mm, z * Sw.Mm });
            double[] s = (double[])((IMathPoint)p.MultiplyTransform(view.ModelToViewTransform)).ArrayData;
            return new[] { s[0] * 1000, s[1] * 1000 };
        }

        /// <summary>View outline on the sheet (mm): x min, y min, x max, y max.</summary>
        public static double[] Outline(IView view) => ((double[])view.GetOutline()).Select(v => v * 1000).ToArray();

        private double[] Apply(double[] pointMm, IMathTransform transform)
        {
            if (transform == null)
            {
                return pointMm;
            }
            IMathPoint p = (IMathPoint)_math.CreatePoint(pointMm.Select(v => v * Sw.Mm).ToArray());
            return ((double[])((IMathPoint)p.MultiplyTransform(transform)).ArrayData).Select(v => v * 1000).ToArray();
        }

        // ---- edges ----

        /// <summary>The edges visible in a view, read with IView.GetVisibleEntities2. Their geometry is brought back to
        /// part coordinates: of the raw and the inverse-transformed coordinates, the one inside the part box wins.</summary>
        public List<ViewEdge> VisibleEdges(IView view)
        {
            List<ViewEdge> list = new List<ViewEdge>();
            IComponent2[] components = Sw.Items<IComponent2>(view.GetVisibleComponents());
            if (components.Length == 0)
            {
                components = new IComponent2[] { null };
            }
            foreach (IComponent2 component in components)
            {
                object[] entities = view.GetVisibleEntities2((Component2)component, (int)swViewEntityType_e.swViewEntityType_Edge) as object[];
                if (entities == null)
                {
                    continue;
                }
                IModelDoc2 model = component != null ? (IModelDoc2)component.GetModelDoc2() : view.ReferencedDocument;
                double[] box = Sw.Box(Sw.SolidBody((IPartDoc)model)).Select(v => v * 1000).ToArray();
                IMathTransform inverse = component?.Transform2 != null ? (IMathTransform)component.Transform2.Inverse() : null;
                List<ViewEdge> raw = new List<ViewEdge>();
                List<ViewEdge> moved = new List<ViewEdge>();
                string part = System.IO.Path.GetFileName(model.GetPathName());
                foreach (IEdge edge in entities.Cast<IEdge>())
                {
                    ICurve curve = (ICurve)edge.GetCurve();
                    ViewEdge r = new ViewEdge { Entity = (IEntity)edge, Component = component, Part = part };
                    if (curve.IsCircle())
                    {
                        double[] p = (double[])curve.CircleParams;
                        r.IsCircle = true;
                        r.Circle = new[] { p[0] * 1000, p[1] * 1000, p[2] * 1000, p[6] * 1000 };
                    }
                    else if (edge.GetStartVertex() != null && edge.GetEndVertex() != null)
                    {
                        // Lines, and other curves by their ends (such as the chamfer curves on the hexagon flats).
                        r.A = Sw.Point(edge.GetStartVertex()).Select(v => v * 1000).ToArray();
                        r.B = Sw.Point(edge.GetEndVertex()).Select(v => v * 1000).ToArray();
                    }
                    else
                    {
                        continue;
                    }
                    raw.Add(r);
                    ViewEdge m = new ViewEdge { Entity = r.Entity, Component = component, Part = part, IsCircle = r.IsCircle };
                    if (r.IsCircle)
                    {
                        double[] c = Apply(r.Circle.Take(3).ToArray(), inverse);
                        m.Circle = new[] { c[0], c[1], c[2], r.Circle[3] };
                    }
                    else
                    {
                        m.A = Apply(r.A, inverse);
                        m.B = Apply(r.B, inverse);
                    }
                    moved.Add(m);
                }
                int inRaw = raw.Count(e => InBox(e, box));
                int inMoved = moved.Count(e => InBox(e, box));
                list.AddRange(inMoved > inRaw ? moved : raw);
            }
            return list;
        }

        private static bool InBox(ViewEdge e, double[] box)
        {
            double[][] points = e.IsCircle ? new[] { e.Circle } : new[] { e.A, e.B };
            const double t = 0.01;
            return points.All(p => p[0] >= box[0] - t && p[0] <= box[3] + t && p[1] >= box[1] - t && p[1] <= box[4] + t && p[2] >= box[2] - t && p[2] <= box[5] + t);
        }

        public static ViewEdge CircleEdge(IEnumerable<ViewEdge> edges, string part, double y, double r, string what)
        {
            ViewEdge[] found = edges.Where(e => e.IsCircle && (part == null || e.Part == part) && Sw.Near(e.Circle[0], 0, 1e-3)
                && Sw.Near(e.Circle[2], 0, 1e-3) && Sw.Near(e.Circle[1], y, 1e-3) && Sw.Near(e.Circle[3], r, 1e-3)).ToArray();
            Sw.Require(found.Length >= 1, "No visible edge for " + what + " (circle r" + Sw.F(r) + " at y " + Sw.F(y) + "). Visible: "
                + string.Join("; ", edges.Where(e => part == null || e.Part == part).Select(e => e.Describe()).Distinct()));
            return found[0];
        }

        /// <summary>A straight edge at height y (part coordinates, mm) that spans x: in a section view, the cut edges.</summary>
        public static ViewEdge HorizontalLine(IEnumerable<ViewEdge> edges, string part, double y, double x, string what)
        {
            return LineEdge(edges, part, e => Sw.Near(e.A[1], y, 1e-3) && Sw.Near(e.B[1], y, 1e-3)
                && Math.Min(e.A[0], e.B[0]) <= x && Math.Max(e.A[0], e.B[0]) >= x, what + " (line at y " + Sw.F(y) + " through x " + Sw.F(x) + ")");
        }

        public static ViewEdge VerticalLine(IEnumerable<ViewEdge> edges, string part, double x, double y, string what)
        {
            return LineEdge(edges, part, e => Sw.Near(e.A[0], x, 1e-3) && Sw.Near(e.B[0], x, 1e-3)
                && Math.Min(e.A[1], e.B[1]) <= y && Math.Max(e.A[1], e.B[1]) >= y, what + " (line at x " + Sw.F(x) + " through y " + Sw.F(y) + ")");
        }

        public static ViewEdge LineEdge(IEnumerable<ViewEdge> edges, string part, Func<ViewEdge, bool> test, string what)
        {
            ViewEdge[] found = edges.Where(e => !e.IsCircle && (part == null || e.Part == part) && test(e)).ToArray();
            Sw.Require(found.Length >= 1, "No visible edge for " + what + ". Visible: "
                + string.Join("; ", edges.Where(e => part == null || e.Part == part).Select(e => e.Describe()).Distinct()));
            return found[0];
        }

        public void Select(IView view, ViewEdge edge, bool append, int mark = 0)
        {
            ISelectData data = (ISelectData)((ISelectionMgr)_doc.SelectionManager).CreateSelectData();
            data.View = (View)view;
            data.Mark = mark;
            Sw.Require(edge.Entity.Select4(append, (SelectData)data), "Could not select the edge " + edge.Describe() + " in " + view.GetName2() + ".");
        }

        // ---- dimensions ----

        /// <summary>Kind: H horizontal, V vertical, D diameter, S smart (AddDimension2).</summary>
        public IDisplayDimension Dimension(IView view, ViewEdge[] edges, char kind, double x, double y, double expected, string what)
        {
            _doc.ClearSelection2(true);
            for (int i = 0; i < edges.Length; i++)
            {
                Select(view, edges[i], i > 0);
            }
            return DimensionSelected(view, kind, x, y, expected, what);
        }

        /// <summary>Dimension on the entities already selected.</summary>
        public IDisplayDimension DimensionSelected(IView view, char kind, double x, double y, double expected, string what)
        {
            double sx = x * Sw.Mm, sy = y * Sw.Mm;
            object created = kind == 'H' ? _doc.AddHorizontalDimension2(sx, sy, 0)
                : kind == 'V' ? _doc.AddVerticalDimension2(sx, sy, 0)
                : kind == 'D' ? _doc.AddDiameterDimension2(sx, sy, 0)
                : _doc.AddDimension2(sx, sy, 0);
            _doc.ClearSelection2(true);
            IDisplayDimension dim = created as IDisplayDimension;
            Sw.Require(dim != null, "The dimension " + what + " was not created in " + view.GetName2() + ".");
            double value = ((IDimension)dim.GetDimension2(0)).Value;
            Sw.Require(Math.Abs(value - expected) < 1e-3, "The dimension " + what + " measures " + Sw.F(value) + ", expected " + Sw.F(expected) + ".");
            int decimals = Decimals(expected);
            dim.SetPrecision3(decimals, decimals, 2, 2);
            return dim;
        }

        private static int Decimals(double value)
        {
            for (int d = 0; d < 3; d++)
            {
                if (Math.Abs(value * Math.Pow(10, d) - Math.Round(value * Math.Pow(10, d))) < 1e-6)
                {
                    return d;
                }
            }
            return 3;
        }

        /// <summary>ISO fit class on a dimension (with its deviations shown), checked against the expected deviations (mm);
        /// if SOLIDWORKS does not give them, the deviations are entered and the class is written after them.</summary>
        public void Fit(IDisplayDimension dim, string fit, bool hole, double lower, double upper)
        {
            IDimensionTolerance tolerance = ((IDimension)dim.GetDimension2(0)).Tolerance;
            int primary = Decimals(((IDimension)dim.GetDimension2(0)).Value);
            int deviation = Decimals(Math.Max(Math.Abs(lower), Math.Abs(upper)));
            dim.SetPrecision3(primary, primary, deviation, deviation);
            tolerance.Type = (int)swTolType_e.swTolFITWITHTOL;
            bool set = hole ? tolerance.SetFitValues(fit, "") : tolerance.SetFitValues("", fit);
            double min = tolerance.GetMinValue() * 1000;
            double max = tolerance.GetMaxValue() * 1000;
            if (set && Math.Abs(min - lower) < 1e-4 && Math.Abs(max - upper) < 1e-4)
            {
                Log.Fact(Name(dim) + " " + fit + ": deviations " + Sw.F(min) + " / +" + Sw.F(max) + " from the SOLIDWORKS fit table");
                return;
            }
            Log.Info(Name(dim) + " " + fit + ": SOLIDWORKS gave " + (set ? Sw.F(min) + " / " + Sw.F(max) : "no fit") + ", deviations entered instead");
            bool symmetric = Math.Abs(lower + upper) < 1e-9;
            tolerance.Type = (int)(symmetric ? swTolType_e.swTolSYMMETRIC : swTolType_e.swTolBILAT);
            Sw.Require(tolerance.SetValues(lower * Sw.Mm, upper * Sw.Mm), "Could not set the deviations of " + Name(dim) + ".");
            dim.SetText((int)swDimensionTextParts_e.swDimensionTextSuffix, " " + fit);
            Log.Fact(Name(dim) + ": " + fit + " " + (symmetric ? "±" + Sw.F(upper) : Sw.F(upper) + " / " + Sw.F(lower)));
        }

        public void Limit(IDisplayDimension dim, bool max)
        {
            IDimensionTolerance tolerance = ((IDimension)dim.GetDimension2(0)).Tolerance;
            tolerance.Type = (int)(max ? swTolType_e.swTolMAX : swTolType_e.swTolMIN);
            Log.Fact(Name(dim) + " = " + Sw.F(((IDimension)dim.GetDimension2(0)).Value) + (max ? " max" : " min"));
        }

        public static string Name(IDisplayDimension dim) => ((IAnnotation)dim.GetAnnotation()).GetName();

        // ---- annotations ----

        public INote Note(string text, double x, double y, IView leaderView = null, ViewEdge leaderEdge = null)
        {
            _doc.ClearSelection2(true);
            if (leaderEdge != null)
            {
                Select(leaderView, leaderEdge, false);
            }
            INote note = _doc.InsertNote(text) as INote;
            _doc.ClearSelection2(true);
            Sw.Require(note != null, "The note \"" + text.Split('\n')[0] + "\" was not created.");
            ((IAnnotation)note.GetAnnotation()).SetPosition2(x * Sw.Mm, y * Sw.Mm, 0);
            return note;
        }

        /// <summary>Cosmetic thread callout of a view, inserted from the model (IDrawingDoc.InsertModelAnnotations3, cosmetic
        /// threads only). Kept if it reads the thread callout without a diameter symbol; two tries (view selected, the second after a
        /// rebuild), then a note with a leader on the edge.</summary>
        /// <summary>Cosmetic threads of a view with none (an assembly view does not show those of its components by
        /// itself): inserted from the model, threads only (IDrawingDoc.InsertModelAnnotations3), the view kept in place.
        /// Returns the count of cosmetic threads the view shows.</summary>
        public int CosmeticThreads(IView view)
        {
            int before = view.GetCThreadCount();
            if (before == 0)
            {
                double[] home = (double[])view.Position;
                _doc.ClearSelection2(true);
                bool selected = _doc.Extension.SelectByID2(view.GetName2(), "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0);
                object inserted = ((IDrawingDoc)_doc).InsertModelAnnotations3((int)swImportModelItemsSource_e.swImportModelItemsFromEntireModel,
                    (int)swInsertAnnotation_e.swInsertCThreads, false, false, false, false);
                _doc.ClearSelection2(true);
                double[] now = (double[])view.Position;
                if (Math.Abs(now[0] - home[0]) > 1e-5 || Math.Abs(now[1] - home[1]) > 1e-5)
                {
                    view.Position = home;
                    _doc.EditRebuild3();
                }
                Log.Info("view " + view.GetName2() + ": cosmetic threads inserted from the model (view selected " + selected + ", "
                    + Sw.Items<object>(inserted).Length + " annotation(s))");
            }
            int count = view.GetCThreadCount();
            Log.Fact("view " + view.GetName2() + " shows " + count + " cosmetic thread(s)");
            return count;
        }

        public IAnnotation ThreadCallout(IView view, string callout, double x, double y, ViewEdge leaderEdge, string fallbackText)
        {
            IDrawingDoc drawing = (IDrawingDoc)_doc;
            double[] home = (double[])view.Position;
            void KeepInPlace(string step)
            {
                double[] now = (double[])view.Position;
                if (Math.Abs(now[0] - home[0]) > 1e-5 || Math.Abs(now[1] - home[1]) > 1e-5)
                {
                    Log.Warn(view.GetName2() + " moved to " + Sw.M(now[0]) + ", " + Sw.M(now[1]) + " mm by " + step + ": put back at "
                        + Sw.M(home[0]) + ", " + Sw.M(home[1]));
                    view.Position = home;
                    _doc.EditRebuild3();
                    now = (double[])view.Position;
                    Sw.Require(Math.Abs(now[0] - home[0]) < 1e-5 && Math.Abs(now[1] - home[1]) < 1e-5, view.GetName2() + " could not be put back.");
                }
            }
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                _doc.ClearSelection2(true);
                if (attempt == 2)
                {
                    // Second try after a rebuild. (Activating the view for it moved the view off the sheet.)
                    _doc.EditRebuild3();
                    KeepInPlace("the rebuild");
                }
                bool selected = _doc.Extension.SelectByID2(view.GetName2(), "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0);
                KeepInPlace("selecting the view");
                IAnnotation[] inserted = Sw.Items<IAnnotation>(drawing.InsertModelAnnotations3((int)swImportModelItemsSource_e.swImportModelItemsFromEntireModel,
                    (int)swInsertAnnotation_e.swInsertCThreads, false, true, false, false));
                _doc.ClearSelection2(true);
                KeepInPlace("InsertModelAnnotations3, try " + attempt);
                Log.Info("view " + view.GetName2() + " shows " + view.GetCThreadCount() + " cosmetic thread(s)");
                // A cosmetic thread comes back as its display (swCThread); its callout is the note ICThread.ThreadCallout.
                IAnnotation[] shown = inserted.Select(a => a.GetSpecificAnnotation() is ICThread ct
                    ? (ct.ThreadCallout is INote n ? (IAnnotation)n.GetAnnotation() : null) : a).ToArray();
                string[] texts = inserted.Select((a, i) => (a.GetSpecificAnnotation() is ICThread ? "thread display, callout " : "")
                    + (shown[i] == null ? "(none)" : "\"" + AnnotationText(shown[i]) + "\"")).ToArray();
                Log.Info("thread callout, try " + attempt + " (view selected " + selected + "): " + inserted.Length + " annotation(s) "
                    + string.Join(" | ", texts));
                int good = Array.FindIndex(shown, a => a != null && AnnotationText(a).Contains(callout) && !AnnotationText(a).Contains("MOD-DIAM"));
                for (int i = 0; i < inserted.Length; i++)
                {
                    // Rejected dimensions or notes are removed; a thread display stays (it draws the thread in the view).
                    if (i != good && !(inserted[i].GetSpecificAnnotation() is ICThread))
                    {
                        _doc.ClearSelection2(true);
                        Sw.Require(inserted[i].Select3(false, null) && _doc.Extension.DeleteSelection2(0), "Could not remove a rejected thread callout.");
                    }
                }
                _doc.ClearSelection2(true);
                if (good >= 0)
                {
                    shown[good].SetPosition2(x * Sw.Mm, y * Sw.Mm, 0);
                    Log.Fact("thread callout " + texts[good] + " from the model in " + view.GetName2() + ", try " + attempt);
                    return shown[good];
                }
            }
            INote note = Note(fallbackText, x, y, view, leaderEdge);
            KeepInPlace("the fallback note");
            IAnnotation annotation = (IAnnotation)note.GetAnnotation();
            Log.Warn("no usable thread callout from the model after 2 tries: note \"" + note.GetText() + "\" with "
                + annotation.GetLeaderCount() + " leader(s) instead");
            return annotation;
        }

        /// <summary>The text an annotation shows: a note's text, or a dimension's prefix, value, suffix and callouts.</summary>
        private static string AnnotationText(IAnnotation annotation)
        {
            object specific = annotation.GetSpecificAnnotation();
            if (specific is INote note)
            {
                return note.GetText();
            }
            if (specific is IDisplayDimension dim)
            {
                Func<swDimensionTextParts_e, string> part = p => dim.GetText((int)p) ?? "";
                return (part(swDimensionTextParts_e.swDimensionTextCalloutAbove) + " " + part(swDimensionTextParts_e.swDimensionTextPrefixDefinition)
                    + part(swDimensionTextParts_e.swDimensionTextPrefix) + (dim.ShowDimensionValue ? Sw.F(((IDimension)dim.GetDimension2(0)).Value) : "")
                    + part(swDimensionTextParts_e.swDimensionTextSuffix) + " " + part(swDimensionTextParts_e.swDimensionTextCalloutBelow)).Trim();
            }
            return "(" + (swAnnotationType_e)annotation.GetType() + ")";
        }

        public IDatumTag DatumOnEdge(IView view, ViewEdge edge, string label, double x, double y)
        {
            _doc.ClearSelection2(true);
            Select(view, edge, false);
            return Datum(label, x, y);
        }

        private IDatumTag Datum(string label, double x, double y)
        {
            IDatumTag tag = _doc.InsertDatumTag2() as IDatumTag;
            _doc.ClearSelection2(true);
            Sw.Require(tag != null, "The datum " + label + " was not created.");
            tag.SetLabel(label);
            IAnnotation annotation = (IAnnotation)tag.GetAnnotation();
            annotation.SetPosition2(x * Sw.Mm, y * Sw.Mm, 0);
            Sw.Require(tag.GetLabel() == label, "The datum reads \"" + tag.GetLabel() + "\", expected " + label + ".");
            double[] p = (double[])annotation.GetPosition();
            int[] attached = Sw.Items<object>(annotation.GetAttachedEntityTypes()).Select(Convert.ToInt32).ToArray();
            if (attached.Length == 0 && annotation.GetAttachedEntityTypes() is int[] ints)
            {
                attached = ints;
            }
            Log.Fact("datum " + label + " (" + annotation.GetName() + ") at " + Sw.F(p[0] * 1000, "0") + ", " + Sw.F(p[1] * 1000, "0")
                + " mm, attached to entity types " + string.Join(",", attached) + ", dangling " + annotation.IsDangling());
            return tag;
        }

        /// <summary>Feature control frame with a leader on an edge: symbol from gtol.sym (ISO library), value, datum.</summary>
        public IGtol Gtol(IView view, ViewEdge edge, string symbol, string value, string datum, double x, double y)
        {
            _doc.ClearSelection2(true);
            Select(view, edge, false);
            IGtol gtol = _doc.InsertGtol() as IGtol;
            _doc.ClearSelection2(true);
            Sw.Require(gtol != null, "The geometric tolerance " + symbol + " was not created.");
            gtol.SetFrameSymbols2(1, symbol, false, "", false, "", "", "", "");
            Sw.Require(gtol.SetFrameValues2(1, value, "", datum, "", ""), "Could not set the values of " + symbol + ".");
            ((IAnnotation)gtol.GetAnnotation()).SetPosition2(x * Sw.Mm, y * Sw.Mm, 0);
            string[] values = Sw.Items<string>(gtol.GetFrameValues(1));
            string[] symbols = Sw.Items<string>(gtol.GetFrameSymbols3(1));
            Log.Fact("geometric tolerance " + string.Join(" ", symbols.Take(1)) + " | " + string.Join(" | ", values.Where(v => !string.IsNullOrEmpty(v)))
                + ", " + ((IAnnotation)gtol.GetAnnotation()).GetLeaderCount() + " leader(s)");
            return gtol;
        }
    }
}
