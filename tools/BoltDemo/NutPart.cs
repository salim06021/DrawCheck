using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace BoltDemo
{
    /// <summary>Wing nut M10 (DIN 315 type), axis +Y, bearing face at y = 0, hub and wings below.</summary>
    internal sealed class NutPart
    {
        private readonly ISldWorks _app;
        private readonly Design _design;

        public NutPart(ISldWorks app, Design design)
        {
            _app = app;
            _design = design;
        }

        public void Build()
        {
            Log.Step("Part " + Design.Nut);
            IModelDoc2 doc = Sw.NewDocument(_app, swUserPreferenceStringValue_e.swDefaultTemplatePart, "part");
            IPartDoc part = (IPartDoc)doc;
            IFeature front = Sw.DefaultPlanes(doc)[0];

            // Hub: cone 20 -> 17 over 10, bored at D1 = 8.376 (the minor diameter of the tapping).
            double R = Design.HubTopDiameter / 2;
            double r = Design.HubBottomDiameter / 2;
            double h = Design.HubHeight;
            double bore = Design.InternalMinor / 2;
            ISketch hubSketch = Sw.BeginSketch(doc, front);
            Sw.Polygon(doc, hubSketch, new[] { new[] { bore, 0.0 }, new[] { R, 0.0 }, new[] { r, -h }, new[] { bore, -h } });
            Sw.Centerline(doc, 0, 5, 0, -h - 5);
            IFeature hubSketchFeature = Sw.EndSketch(doc, hubSketch, "Sketch-Hub");
            Sw.Revolve(doc, hubSketchFeature, cut: false, "Hub");
            double hub = Math.PI * h / 3 * (R * R + R * r + r * r) - Math.PI * bore * bore * h;
            double v = Sw.CheckVolume(part, "hub", hub, 0.01);

            // Wings: the outline and its mirror, 4 thick, symmetric about the front plane.
            ISketch wingSketch = Sw.BeginSketch(doc, front);
            double[][] right = Design.Wing.Select(p => new[] { p[0], -p[1] }).ToArray();
            double[][] left = right.Select(p => new[] { -p[0], p[1] }).Reverse().ToArray();
            Sw.Polygon(doc, wingSketch, right);
            Sw.Polygon(doc, wingSketch, left);
            IFeature wingSketchFeature = Sw.EndSketch(doc, wingSketch, "Sketch-Wings");
            doc.ClearSelection2(true);
            Sw.Require(wingSketchFeature.Select2(false, 0), "Could not select the wing sketch.");
            IFeature wings = doc.FeatureManager.FeatureExtrusion3(true, false, false, (int)swEndConditions_e.swEndCondMidPlane, 0,
                Design.WingThickness * Sw.Mm, 0, false, false, false, false, 0, 0, false, false, false, false, true, false, true,
                (int)swStartConditions_e.swStartSketchPlane, 0, false);
            Sw.Require(wings != null, "The wing extrusion failed.");
            wings.Name = "Wings";
            double after = Sw.Volume(Sw.SolidBody(part)) * 1e9;
            double wingsAlone = 2 * Area(Design.Wing) * Design.WingThickness;
            double overlap = 2 * HubOverlap(Design.Wing, R, r, h, Design.WingThickness / 2);
            Log.Info("wings alone " + Sw.F(wingsAlone, "0.00") + " mm3, of which " + Sw.F(overlap, "0.00") + " inside the hub (numerical)");
            v = Sw.CheckVolume(part, "hub + wings", v + wingsAlone - overlap, 0.5);

            // R3 on the 3 outer corners of each wing: edges along Z.
            IBody2 body = Sw.SolidBody(part);
            List<IEdge> corners = new List<IEdge>();
            double removed = 0;
            foreach (double[] corner in Design.WingFilletCorners)
            {
                foreach (int side in new[] { 1, -1 })
                {
                    double x = side * corner[0] * Sw.Mm;
                    double y = -corner[1] * Sw.Mm;
                    IEdge[] found = Sw.LineEdges(body, (a, b) => Sw.Near(a[0], x) && Sw.Near(b[0], x) && Sw.Near(a[1], y) && Sw.Near(b[1], y));
                    Sw.Require(found.Length == 1, "Expected 1 edge at the wing corner (" + Sw.M(x) + ", " + Sw.M(y) + "), found " + found.Length + ".");
                    corners.Add(found[0]);
                }
                removed += 2 * CornerArea(Design.Wing, corner, Design.WingFillet) * Design.WingThickness;
            }
            Sw.Fillet(doc, corners, Design.WingFillet * Sw.Mm, "Fillet-WingCorners");
            v = Sw.CheckVolume(part, "wing fillets R3", v - removed, 0.05);

            // Cosmetic thread M10 x 1.5 - 6H through the bore, from the bearing face. "Through" first; "up to next" and blind
            // over the 10 of the hub give the same length if SOLIDWORKS refuses it.
            body = Sw.SolidBody(part);
            IEdge boreEdge = Sw.CircleEdge(body, 0, bore * Sw.Mm, "the bore edge on the bearing face");
            IFeature thread = null;
            foreach (swCosmeticThreadType_e end in new[] { swCosmeticThreadType_e.swApplyCosmeticThread_ThroughFeature,
                swCosmeticThreadType_e.swApplyCosmeticThread_UpToNext, swCosmeticThreadType_e.swApplyCosmeticThread_Blind })
            {
                Sw.SelectEdges(doc, new[] { boreEdge });
                thread = doc.FeatureManager.InsertCosmeticThread3((int)swCosmeticStandardType_e.swStandardType_StandardNone, "", "",
                    Design.D * Sw.Mm, (int)end, h * Sw.Mm, "M10x1,5 - 6H");
                doc.ClearSelection2(true);
                if (thread != null)
                {
                    Log.Info("nut thread end condition: " + end);
                    break;
                }
                Log.Warn("nut thread with end condition " + end + " refused");
            }
            Sw.Require(thread != null, "The cosmetic thread of the nut failed.");
            thread.Name = "Thread-M10x1.5-6H";
            BoltPart.RequireThread(doc, "M10x1,5 - 6H");

            // Box of the plain geometry: once the thread is cut, SOLIDWORKS gives a loose box.
            doc.EditRebuild3();
            double[] box = Sw.Box(Sw.SolidBody(part));
            Log.Fact("nut box (mm): " + Sw.DescribeBox(box));
            Sw.Require(Sw.Near(box[0], -Design.NutSpan / 2 * Sw.Mm, 1e-6) && Sw.Near(box[3], Design.NutSpan / 2 * Sw.Mm, 1e-6)
                && Sw.Near(box[1], -Design.NutHeight * Sw.Mm, 1e-6) && Sw.Near(box[4], 0, 1e-6), "Unexpected nut box.");
            // Modelled tapping M10 x 1.5 - 6H through the bore. Phase: in the assembly the nut grooves face the bolt
            // teeth, whose centres are half a pitch above the bolt groove centres (bolt helix start: one pitch below the
            // tip); in nut coordinates y_nut = y_assembly + NutOffset. Groove centres from below the hub (-10) to above
            // the bearing face (0), so that the cut goes through.
            double P = Design.Pitch;
            double phase = -Design.Length - P + P / 2 + Design.NutOffset;
            double startY = phase + P * Math.Floor((-h - 1 - phase) / P);
            double endY = startY + P * Math.Ceiling((1 - startY) / P);
            ModelledThread.Groove groove = ModelledThread.NutGroove();
            double removedByThread = ModelledThread.ExpectedRemoved(groove, startY, endY,
                y => y >= -h && y <= 0 ? (bore, 2 * R) : (0, 0), -h, 0);
            List<IFeature> modelled = ModelledThread.Cut(doc, "ThreadCut-M10x1.5-6H", groove, startY, endY, 4.6);
            double detailed = Sw.CheckVolume(part, "modelled tapping (removes " + Sw.F(removedByThread, "0.00") + " mm3)",
                v - removedByThread, Math.Max(1.0, 0.005 * removedByThread));


            Sw.SaveAs(doc, _design.PathOf(Design.Nut));
            // Configurations once the part is saved (AddConfiguration3 on the unsaved part failed in SOLIDWORKS).
            ModelledThread.Configurations(doc, thread, modelled, detailed, v);
            bool material = Sw.SetMaterial(part, new[] { "SolidWorks DIN Materials|1.0038 (S235JRG2)", "SolidWorks DIN Materials|1.0037 (S235JR)", "SOLIDWORKS DIN Materials|1.0038 (S235JRG2)" });
            Sw.SetProperty(doc, "Description", "Écrou papillon M10");
            Sw.SetProperty(doc, "PartNo", "VM10-EP-002");
            Sw.SetProperty(doc, "Material", "Acier S235 (EN 10025-2)");
            Sw.SetProperty(doc, "Finish", "Zingué Fe/Zn 8 (ISO 4042), sans Cr VI");
            ModelledThread.LinkWeight(doc, Design.Nut, material);
            doc.EditRebuild3();
            Log.Fact("mass " + Sw.Resolved(doc, "Weight") + " (SolidCraft at 7.85 g/cm3: 33.8 g)");
            Sw.Save(doc);
            Sw.Close(_app, doc);
        }

        private static double Area(double[][] polygon)
        {
            double sum = 0;
            for (int i = 0; i < polygon.Length; i++)
            {
                double[] a = polygon[i];
                double[] b = polygon[(i + 1) % polygon.Length];
                sum += a[0] * b[1] - b[0] * a[1];
            }
            return Math.Abs(sum) / 2;
        }

        /// <summary>Volume (mm3) of one wing (|z| &lt;= halfThickness) inside the hub cone, integrated on a grid
        /// over (x, depth), the z extent being exact.</summary>
        private static double HubOverlap(double[][] wing, double rTop, double rBottom, double height, double halfThickness)
        {
            const double step = 0.005;
            double volume = 0;
            for (double u = step / 2; u < height; u += step)
            {
                double radius = rTop + (rBottom - rTop) * u / height;
                for (double x = step / 2; x < radius; x += step)
                {
                    if (Inside(wing, x, u))
                    {
                        volume += 2 * Math.Min(halfThickness, Math.Sqrt(radius * radius - x * x)) * step * step;
                    }
                }
            }
            return volume;
        }

        private static bool Inside(double[][] polygon, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                if ((polygon[i][1] > y) != (polygon[j][1] > y)
                    && x < (polygon[j][0] - polygon[i][0]) * (y - polygon[i][1]) / (polygon[j][1] - polygon[i][1]) + polygon[i][0])
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        /// <summary>Area cut off a convex polygon corner by a fillet of radius rf: rf^2 (cot(a/2) - (pi - a)/2).</summary>
        private static double CornerArea(double[][] polygon, double[] corner, double rf)
        {
            int i = Array.FindIndex(polygon, p => p[0] == corner[0] && p[1] == corner[1]);
            double[] prev = polygon[(i + polygon.Length - 1) % polygon.Length];
            double[] next = polygon[(i + 1) % polygon.Length];
            double ux = prev[0] - corner[0], uy = prev[1] - corner[1];
            double wx = next[0] - corner[0], wy = next[1] - corner[1];
            double angle = Math.Acos((ux * wx + uy * wy) / Math.Sqrt((ux * ux + uy * uy) * (wx * wx + wy * wy)));
            return rf * rf * (1 / Math.Tan(angle / 2) - (Math.PI - angle) / 2);
        }
    }
}
