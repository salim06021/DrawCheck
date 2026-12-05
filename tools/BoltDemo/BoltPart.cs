using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace BoltDemo
{
    /// <summary>Hex flange bolt ISO 4162 M10 x 40, class 8.8, axis +Y, bearing face of the flange at y = 0.</summary>
    internal sealed class BoltPart
    {
        private readonly ISldWorks _app;
        private readonly Design _design;

        public BoltPart(ISldWorks app, Design design)
        {
            _app = app;
            _design = design;
        }

        public void Build()
        {
            Log.Step("Part " + Design.Bolt);
            IModelDoc2 doc = Sw.NewDocument(_app, swUserPreferenceStringValue_e.swDefaultTemplatePart, "part");
            IPartDoc part = (IPartDoc)doc;
            IFeature[] planes = Sw.DefaultPlanes(doc);
            IFeature front = planes[0];
            IFeature top = planes[1];

            double rFlange = Design.FlangeDiameter / 2;
            double r = Design.D / 2;

            // Flange and shank: one revolved profile, closed by the axis.
            ISketch profile = Sw.BeginSketch(doc, front);
            Sw.Polygon(doc, profile, new[]
            {
                new[] { 0.0, Design.FlangeThickness }, new[] { rFlange, Design.FlangeThickness }, new[] { rFlange, 0.0 },
                new[] { r, 0.0 }, new[] { r, -Design.Length }, new[] { 0.0, -Design.Length },
            }, closeWithCenterline: true);
            IFeature profileSketch = Sw.EndSketch(doc, profile, "Sketch-FlangeShank");
            Sw.Revolve(doc, profileSketch, cut: false, "FlangeShank");
            double flange = Math.PI * rFlange * rFlange * Design.FlangeThickness;
            double shank = Math.PI * r * r * Design.Length;
            Sw.CheckVolume(part, "flange + shank", flange + shank, 0.01);

            // Hexagon 15 across flats, flats parallel to X, from the bearing face up to k = 10.4 (merged with the flange).
            ISketch hexSketch = Sw.BeginSketch(doc, top);
            double rc = Design.AcrossFlats / Math.Sqrt(3);
            Sw.Polygon(doc, hexSketch, Enumerable.Range(0, 6)
                .Select(i => new[] { rc * Math.Cos(i * Math.PI / 3), rc * Math.Sin(i * Math.PI / 3) }).ToArray());
            IFeature hexSketchFeature = Sw.EndSketch(doc, hexSketch, "Sketch-Hexagon");
            Extrude(doc, part, hexSketchFeature, Design.HeadHeight, "Hexagon");
            double hexArea = Math.Sqrt(3) / 2 * Design.AcrossFlats * Design.AcrossFlats;
            double raw = flange + shank + hexArea * (Design.HeadHeight - Design.FlangeThickness);
            Sw.CheckVolume(part, "flange + shank + hexagon (SolidCraft: 5524.89)", raw, 0.01);

            // Tip: ISO 4753 chamfered end, 1 x 45 degrees (to diameter 8 < d3 8.16).
            IBody2 body = Sw.SolidBody(part);
            Sw.SelectEdges(doc, new[] { Sw.CircleEdge(body, -Design.Length * Sw.Mm, r * Sw.Mm, "the tip edge") });
            IFeature tip = doc.FeatureManager.InsertFeatureChamfer(0, (int)swChamferType_e.swChamferAngleDistance,
                Design.TipChamfer * Sw.Mm, Math.PI / 4, 0, 0, 0, 0);
            Sw.Require(tip != null, "The tip chamfer failed.");
            tip.Name = "Chamfer-Tip";
            double c = Design.TipChamfer;
            double v = Sw.CheckVolume(part, "tip chamfer", raw - 2 * Math.PI * (r - c / 3) * c * c / 2, 0.01);

            // Head: 30 degree chamfer from diameter 15 on the top of the hexagon (revolved cut, triangle past the corners).
            ISketch chamferSketch = Sw.BeginSketch(doc, front);
            double r0 = Design.HeadChamferStart / 2;
            double rOut = 12;
            double k = Design.HeadHeight;
            Sw.Polygon(doc, chamferSketch, new[] { new[] { r0, k }, new[] { rOut, k }, new[] { rOut, k - (rOut - r0) * Math.Tan(Math.PI / 6) } });
            Sw.Centerline(doc, 0, -5, 0, k);
            IFeature chamferSketchFeature = Sw.EndSketch(doc, chamferSketch, "Sketch-HeadChamfer");
            Sw.Revolve(doc, chamferSketchFeature, cut: true, "Chamfer-Head30");
            double afterHead = Sw.Volume(Sw.SolidBody(part)) * 1e9;
            Log.Fact("head chamfer removed " + Sw.F(v - afterHead, "0.00") + " mm3");
            Sw.Require(v - afterHead > 1 && v - afterHead < 60, "The 30 degree head chamfer removed " + Sw.F(v - afterHead) + " mm3.");
            v = afterHead;

            // Fillets: under the head R0.6, hexagon to flange R0.4, flange rim R0.5.
            body = Sw.SolidBody(part);
            Sw.Fillet(doc, new[] { Sw.CircleEdge(body, 0, r * Sw.Mm, "the under-head edge") }, Design.UnderHeadFillet * Sw.Mm, "Fillet-UnderHead");
            v = Check(part, "under-head fillet R0.6", v, Spandrel(Design.UnderHeadFillet, r, outside: true), 0.05);

            body = Sw.SolidBody(part);
            double side = Design.AcrossFlats / Math.Sqrt(3);
            IEdge[] hexBottom = Sw.LineEdges(body, (a, b) => Sw.Near(a[1], Design.FlangeThickness * Sw.Mm) && Sw.Near(b[1], Design.FlangeThickness * Sw.Mm)
                && Sw.Near(Distance(a, b), side * Sw.Mm, 1e-6));
            Sw.Require(hexBottom.Length == 6, "Expected the 6 edges hexagon / flange, found " + hexBottom.Length + ".");
            Sw.Fillet(doc, hexBottom, Design.HexFlangeFillet * Sw.Mm, "Fillet-HexFlange");
            double rr = Design.HexFlangeFillet;
            v = Check(part, "hexagon-flange fillet R0.4", v, rr * rr * (1 - Math.PI / 4) * 6 * side, 0.4);

            body = Sw.SolidBody(part);
            Sw.Fillet(doc, new[] { Sw.CircleEdge(body, Design.FlangeThickness * Sw.Mm, rFlange * Sw.Mm, "the flange rim") },
                Design.FlangeRimFillet * Sw.Mm, "Fillet-FlangeRim");
            v = Check(part, "flange rim fillet R0.5", v, -Spandrel(Design.FlangeRimFillet, rFlange, outside: false), 0.05);

            // Cosmetic thread M10 x 1.5 - 6g, b = 26 from the tip: from the end of the chamfer (y = -39) over 25.
            body = Sw.SolidBody(part);
            Sw.SelectEdges(doc, new[] { Sw.CircleEdge(body, (-Design.Length + c) * Sw.Mm, r * Sw.Mm, "the thread start edge") });
            IFeature thread = doc.FeatureManager.InsertCosmeticThread3((int)swCosmeticStandardType_e.swStandardType_StandardNone, "", "",
                Design.ExternalMinor * Sw.Mm, (int)swCosmeticThreadType_e.swApplyCosmeticThread_Blind,
                (Design.ThreadLength - c) * Sw.Mm, "M10x1,5 - 6g");
            Sw.Require(thread != null, "The cosmetic thread failed.");
            thread.Name = "Thread-M10x1.5-6g";
            doc.ClearSelection2(true);
            RequireThread(doc, "M10x1,5 - 6g");
            double depth = ((ICosmeticThreadFeatureData)thread.GetDefinition()).BlindDepth / Sw.Mm;
            Log.Fact("bolt thread from y " + Sw.F(-Design.Length + c) + " to y " + Sw.F(-Design.Length + c + depth) + ": "
                + Sw.F(c + depth) + " mm from the tip (b = " + Sw.F(Design.ThreadLength) + ")");
            Sw.Require(Sw.Near(c + depth, Design.ThreadLength, 1e-6), "The bolt thread does not end " + Design.ThreadLength + " mm from the tip.");

            // Box of the plain geometry: once the thread is cut, SOLIDWORKS gives a loose box.
            doc.EditRebuild3();
            double[] box = Sw.Box(Sw.SolidBody(part));
            Log.Fact("bolt box (mm): " + Sw.DescribeBox(box));
            Sw.Require(Sw.Near(box[1], -Design.Length * Sw.Mm, 1e-6) && Sw.Near(box[4], Design.HeadHeight * Sw.Mm, 1e-6)
                && Sw.Near(box[3], rFlange * Sw.Mm, 1e-6), "Unexpected bolt box.");
            // Modelled thread M10 x 1.5 - 6g: groove centres from one pitch below the tip (the groove enters through the
            // 45 degree chamfer) up to 26 mm from the tip.
            ModelledThread.Groove groove = ModelledThread.BoltGroove();
            double startY = -Design.Length - Design.Pitch;
            double endY = -Design.Length + Design.ThreadLength;
            double removed = ModelledThread.ExpectedRemoved(groove, startY, endY,
                y => y < -Design.Length ? (0, 0) : y < -Design.Length + c ? (0, r - c + (y + Design.Length)) : (0, r),
                -Design.Length, endY + 1);
            List<IFeature> modelled = ModelledThread.Cut(doc, "ThreadCut-M10x1.5-6g", groove, startY, endY, 4.5);
            double detailed = Sw.CheckVolume(part, "modelled thread (removes " + Sw.F(removed, "0.00") + " mm3)", v - removed, Math.Max(1.0, 0.005 * removed));


            Sw.SaveAs(doc, _design.PathOf(Design.Bolt));
            // Configurations once the part is saved (AddConfiguration3 on the unsaved part failed in SOLIDWORKS).
            ModelledThread.Configurations(doc, thread, modelled, detailed, v);
            bool material = Sw.SetMaterial(part, new[] { "SolidWorks DIN Materials|1.1191 (C45E)", "SOLIDWORKS DIN Materials|1.1191 (C45E)", "solidworks materials|AISI 1045 Acier étiré à froid" });
            Sw.SetProperty(doc, "Description", "Vis H M10x40 à embase");
            Sw.SetProperty(doc, "PartNo", "VM10-EP-001");
            Sw.SetProperty(doc, "Material", "Acier classe 8.8 (ISO 898-1)");
            Sw.SetProperty(doc, "Finish", "Zingué Fe/Zn 8 (ISO 4042), sans Cr VI");
            ModelledThread.LinkWeight(doc, Design.Bolt, material);
            doc.EditRebuild3();
            Log.Fact("mass " + Sw.Resolved(doc, "Weight") + " (SolidCraft at 7.85 g/cm3: 39.9 g)");
            Sw.Save(doc);
            Sw.Close(_app, doc);
        }

        private static void Extrude(IModelDoc2 doc, IPartDoc part, IFeature sketch, double depth, string name)
        {
            foreach (bool reverse in new[] { false, true })
            {
                doc.ClearSelection2(true);
                Sw.Require(sketch.Select2(false, 0), "Could not select " + sketch.Name + ".");
                IFeature feature = doc.FeatureManager.FeatureExtrusion3(true, false, reverse, (int)swEndConditions_e.swEndCondBlind, 0,
                    depth * Sw.Mm, 0, false, false, false, false, 0, 0, false, false, false, false, true, false, true,
                    (int)swStartConditions_e.swStartSketchPlane, 0, false);
                if (feature != null && Sw.Near(Sw.Box(Sw.SolidBody(part))[4], depth * Sw.Mm, 1e-6))
                {
                    feature.Name = name;
                    return;
                }
                if (feature != null)
                {
                    Log.Info(name + ": extruded the wrong way, trying the other direction");
                    Sw.Delete(doc, feature);
                }
            }
            throw new DemoException("The extrusion " + name + " failed in both directions.");
        }

        /// <summary>Volume (mm3) of the material between a fillet of radius rf and its corner, revolved around the
        /// axis; the corner is on radius rc, the fillet lies outside (larger radius) or inside it.</summary>
        private static double Spandrel(double rf, double rc, bool outside)
        {
            double area = rf * rf * (1 - Math.PI / 4);
            double offset = (10 - 3 * Math.PI) / (3 * (4 - Math.PI)) * rf;
            return 2 * Math.PI * (outside ? rc + offset : rc - offset) * area;
        }

        private static double Check(IPartDoc part, string stage, double before, double delta, double tolerance)
        {
            return Sw.CheckVolume(part, stage, before + delta, tolerance);
        }

        private static double Distance(double[] a, double[] b) =>
            Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));

        /// <summary>Exactly one cosmetic thread in the FeatureManager tree, with this callout; logs where it is listed.</summary>
        internal static void RequireThread(IModelDoc2 doc, string callout)
        {
            var threads = Sw.CosmeticThreads(doc);
            foreach (var (thread, under) in threads)
            {
                ICosmeticThreadFeatureData data = (ICosmeticThreadFeatureData)thread.GetDefinition();
                Log.Fact(doc.GetTitle() + ": \"" + thread.Name + "\" (" + thread.GetTypeName2() + ") under "
                    + under + ", diameter " + Sw.M(data.Diameter) + ", depth " + Sw.M(data.BlindDepth) + ", end condition "
                    + (swCosmeticThreadType_e)data.EndCondition + ", callout \"" + data.ThreadCallout + "\"");
            }
            Sw.Require(threads.Count == 1, threads.Count + " cosmetic threads in the tree, expected 1.");
            Sw.Require(((ICosmeticThreadFeatureData)threads[0].Thread.GetDefinition()).ThreadCallout == callout,
                "The cosmetic thread callout is not \"" + callout + "\".");
        }
    }
}
