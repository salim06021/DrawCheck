using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace BoltDemo
{
    /// <summary>
    /// Modelled ISO metric thread M10 x 1.5 (ISO 68-1 basic profile, 60 degrees), right-hand, axis +Y: a helix and a
    /// swept cut of the groove profile, sketched in the Front plane (XY) on +X. The helix starts at angle 0 (+X, z = 0)
    /// with a groove centre on its start plane and rises one pitch per turn (right-hand rule about +Y).
    /// A groove profile is given by its half-width at a radius: halfWidth(r) = rootHalf + |r - rootRadius| tan 30.
    /// </summary>
    internal static class ModelledThread
    {
        public const string Detailed = "Detaillee";
        public const string Simplified = "Simplifiee";

        private static readonly double Tan30 = Math.Tan(Math.PI / 6);
        private const double P = Design.Pitch;
        private const double H = 0.8660254037844386 * P;   // height of the fundamental triangle

        /// <summary>Bolt groove, 6g: root at d3 / 2 (rounded root of ISO 68-1 taken flat), flanks moved by es = -0.032 on
        /// the pitch diameter (0.016 on the radius, so 0.016 tan 30 axially on each flank); open above the crest.</summary>
        public static Groove BoltGroove()
        {
            double rootRadius = Design.ExternalMinor / 2;                      // 4.080
            double basicHalfAtMajor = 7 * P / 16;                               // tooth crest P/8
            double rootHalf = basicHalfAtMajor - (Design.D / 2 - rootRadius) * Tan30 + 0.016 * Tan30;
            return new Groove("bolt 6g", rootRadius, rootHalf, inner: rootRadius, outer: Design.D / 2 + 0.1, outward: true);
        }

        /// <summary>Nut groove, 6H: basic flanks (EI = 0), root flat P/8 at D / 2, taken 0.01 beyond (D max is free) so
        /// that the bolt crest at d / 2 does not touch it; open inside the bore (D1 / 2 = 4.188).</summary>
        public static Groove NutGroove()
        {
            double rootRadius = Design.D / 2 + 0.01;
            double rootHalf = P / 16 - 0.01 * Tan30;
            return new Groove("nut 6H", rootRadius, rootHalf, inner: 4.10, outer: rootRadius, outward: false);
        }

        internal sealed class Groove
        {
            public Groove(string name, double rootRadius, double rootHalf, double inner, double outer, bool outward)
            {
                Name = name;
                RootRadius = rootRadius;
                RootHalf = rootHalf;
                Inner = inner;
                Outer = outer;
                Outward = outward;
            }

            public string Name { get; }
            public double RootRadius { get; }
            public double RootHalf { get; }
            public double Inner { get; }
            public double Outer { get; }
            public bool Outward { get; }   // true: the groove widens outwards (external thread)

            public double HalfWidth(double r) => RootHalf + Math.Abs(r - RootRadius) * Tan30;

            /// <summary>The profile (r, axial offset from the groove centre), closed.</summary>
            public double[][] Profile() => new[]
            {
                new[] { Inner, -HalfWidth(Inner) }, new[] { Outer, -HalfWidth(Outer) },
                new[] { Outer, HalfWidth(Outer) }, new[] { Inner, HalfWidth(Inner) },
            };

            public string Describe() => Name + ": r " + Sw.F(Inner, "0.000") + " to " + Sw.F(Outer, "0.000") + ", width "
                + Sw.F(2 * HalfWidth(Inner), "0.000") + " to " + Sw.F(2 * HalfWidth(Outer), "0.000") + " (pitch " + Sw.F(P) + ")";
        }

        /// <summary>
        /// Volume (mm3) the helical groove removes from a body of revolution described by its material radii at each y:
        /// a point (r, y) is in the groove for the helix angles where |y - (startY + P angle / 2 pi)| &lt;= halfWidth(r),
        /// angle in [0, 2 pi turns]; integrated on a grid. Independent of SOLIDWORKS: checks the swept cut.
        /// </summary>
        public static double ExpectedRemoved(Groove groove, double startY, double endY, Func<double, (double Min, double Max)> material,
            double yFrom, double yTo)
        {
            const double step = 0.004;
            double phiMax = 2 * Math.PI * (endY - startY) / P;
            double volume = 0;
            for (double y = yFrom + step / 2; y < yTo; y += step)
            {
                (double min, double max) = material(y);
                double r0 = Math.Max(min, groove.Inner);
                double r1 = Math.Min(max, groove.Outer);
                for (double r = r0 + step / 2; r < r1; r += step)
                {
                    double h = groove.HalfWidth(r);
                    double a = Math.Max(0, (y - h - startY) * 2 * Math.PI / P);
                    double b = Math.Min(phiMax, (y + h - startY) * 2 * Math.PI / P);
                    if (b > a)
                    {
                        volume += r * (b - a) * step * step;
                    }
                }
            }
            return volume;
        }

        /// <summary>Plane at startY, helix base circle, helix (checked: start on +X at startY, right-hand), groove
        /// profile in the Front plane, swept cut. Returns the features, in the order of the tree.</summary>
        public static List<IFeature> Cut(IModelDoc2 doc, string name, Groove groove, double startY, double endY, double helixRadius)
        {
            IFeature[] planes = Sw.DefaultPlanes(doc);
            IFeature front = planes[0];
            IFeature top = planes[1];
            List<IFeature> features = new List<IFeature>();
            Log.Info(name + ": " + groove.Describe() + "; groove centres from y " + Sw.F(startY) + " to " + Sw.F(endY)
                + " (" + Sw.F((endY - startY) / P, "0.###") + " turns)");

            // Plane of the helix start, parallel to Top (y = 0), at startY.
            doc.ClearSelection2(true);
            Sw.Require(top.Select2(false, 0), "Could not select " + top.Name + ".");
            int constraint = (int)swRefPlaneReferenceConstraints_e.swRefPlaneReferenceConstraint_Distance
                | (startY < 0 ? (int)swRefPlaneReferenceConstraints_e.swRefPlaneReferenceConstraint_OptionFlip : 0);
            IFeature plane = doc.FeatureManager.InsertRefPlane(constraint, Math.Abs(startY) * Sw.Mm, 0, 0, 0, 0) as IFeature;
            doc.ClearSelection2(true);
            Sw.Require(plane != null, "The plane of " + name + " was not created.");
            plane.Name = name + "-Plane";
            features.Add(plane);

            ISketch baseSketch = Sw.BeginSketch(doc, plane);
            Sw.Require(doc.SketchManager.CreateCircleByRadius(0, 0, 0, helixRadius * Sw.Mm) != null, "The helix circle was not created.");
            IFeature baseFeature = Sw.EndSketch(doc, baseSketch, name + "-HelixCircle");
            features.Add(baseFeature);

            IFeature helix = Helix(doc, name, baseFeature, startY, endY, helixRadius);
            features.Add(helix);

            ISketch profileSketch = Sw.BeginSketch(doc, front);
            Sw.Polygon(doc, profileSketch, groove.Profile().Select(p => new[] { p[0], startY + p[1] }).ToArray());
            IFeature profile = Sw.EndSketch(doc, profileSketch, name + "-Profile");
            features.Add(profile);

            doc.ClearSelection2(true);
            Sw.Require(profile.Select2(false, 1) && helix.Select2(true, 4), "Could not select the profile and the helix of " + name + ".");
            IFeature cut = doc.FeatureManager.InsertCutSwept5(false, true, (int)swTwistControlType_e.swTwistControlFollowPath, false, false,
                0, 0, false, 0, 0, 0, 0, true, true, 0, true, false, false, false, false, 0, (int)swSweepDirection_e.swSweepDirection1);
            doc.ClearSelection2(true);
            Sw.Require(cut != null, "The swept cut of " + name + " failed.");
            cut.Name = name;
            features.Add(cut);
            return features;
        }

        /// <summary>Helix from the circle on the start plane, up (+Y) to endY. Its geometry is read back: if it starts
        /// elsewhere than +X or turns the wrong way, it is made again once with the start angle or the direction
        /// corrected; a second mismatch stops the run.</summary>
        private static IFeature Helix(IModelDoc2 doc, string name, IFeature circle, double startY, double endY, double radius)
        {
            // A helix of a circle sketched on a plane parallel to Top starts at +Z for a start angle of 0 and at +X for 90
            // degrees (seen on SOLIDWORKS 2026); counter-clockwise gives a right-hand helix going up.
            bool clockwise = false;
            double startAngle = Math.PI / 2;
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                doc.ClearSelection2(true);
                Sw.Require(circle.Select2(false, 0), "Could not select the helix circle.");
                doc.InsertHelix(false, clockwise, false, false, (int)swHelixDefinedBy_e.swHelixDefinedByHeightAndPitch,
                    (endY - startY) * Sw.Mm, P * Sw.Mm, (endY - startY) / P, 0, startAngle);
                doc.ClearSelection2(true);
                IFeature helix = (IFeature)doc.FeatureByPositionReverse(0);
                Sw.Require(helix != null && helix.GetSpecificFeature2() is IReferenceCurve, "The helix of " + name + " was not created.");
                helix.Name = name + "-Helix";

                (double[] start, double[] end, double[] next) = HelixPoints(helix);
                double angle = Math.Atan2(-start[2], start[0]);           // right-hand angle about +Y from +X
                double turn = Math.Atan2(-next[2], next[0]) - angle;       // > 0: right-hand while rising
                bool rightHand = Math.Sin(turn) > 0;
                Log.Fact(helix.Name + ": start (" + Sw.F(start[0], "0.###") + ", " + Sw.F(start[1], "0.###") + ", " + Sw.F(start[2], "0.###")
                    + "), end y " + Sw.F(end[1], "0.###") + ", " + (rightHand ? "right-hand" : "LEFT-HAND") + ", start angle "
                    + Sw.F(angle * 180 / Math.PI, "0.##") + " deg");
                bool atStart = Sw.Near(start[1], startY, 1e-4) && Sw.Near(end[1], endY, 1e-4) && Sw.Near(start[0], radius, 1e-4)
                    && Sw.Near(start[2], 0, 1e-4);
                if (atStart && rightHand)
                {
                    return helix;
                }
                Sw.Require(attempt == 1 && Sw.Near(start[1], startY, 1e-4) && Sw.Near(end[1], endY, 1e-4),
                    helix.Name + " is still wrong after one correction (start y " + Sw.F(start[1]) + ", end y " + Sw.F(end[1]) + ").");
                Sw.Delete(doc, helix);
                if (!rightHand)
                {
                    clockwise = !clockwise;
                }
                if (!atStart)
                {
                    startAngle -= angle;
                }
                Log.Info(name + ": helix made again with clockwise " + clockwise + ", start angle " + Sw.F(startAngle * 180 / Math.PI, "0.##") + " deg");
            }
            throw new DemoException("unreachable");
        }

        /// <summary>The lowest point of the helix (its start), the highest (its end), and a point just after the start (mm).</summary>
        private static (double[] Start, double[] End, double[] Next) HelixPoints(IFeature helix)
        {
            IEdge[] segments = Sw.Items<IEdge>(((IReferenceCurve)helix.GetSpecificFeature2()).GetSegments());
            Sw.Require(segments.Length > 0, "The helix has no segment.");
            double[] start = null, end = null, next = null;
            foreach (IEdge edge in segments)
            {
                double[] p = (double[])edge.GetCurveParams2();
                double[] a = { p[0] * 1000, p[1] * 1000, p[2] * 1000 };
                double[] b = { p[3] * 1000, p[4] * 1000, p[5] * 1000 };
                ICurve curve = (ICurve)edge.GetCurve();
                bool aLow = a[1] <= b[1];
                double[] low = aLow ? a : b;
                double[] high = aLow ? b : a;
                if (start == null || low[1] < start[1])
                {
                    start = low;
                    double t = aLow ? p[6] + (p[7] - p[6]) * 1e-3 : p[7] - (p[7] - p[6]) * 1e-3;
                    next = ((double[])curve.Evaluate2(t, 0)).Take(3).Select(v => v * 1000).ToArray();
                }
                if (end == null || high[1] > end[1])
                {
                    end = high;
                }
            }
            return (start, end, next);
        }

        /// <summary>Weight property: the mass of the "Detaillee" configuration (the real part) whichever configuration is
        /// shown, i.e. also in the drawing, whose views use "Simplifiee". Checked in both configurations; if SOLIDWORKS
        /// does not resolve the link, the value is written as a number.</summary>
        public static void LinkWeight(IModelDoc2 doc, string file, bool material)
        {
            IPartDoc part = (IPartDoc)doc;
            Activate(doc, Detailed);
            doc.EditRebuild3();
            double grams = material ? Sw.Mass(doc) * 1000 : Sw.Volume(Sw.SolidBody(part)) * 1e9 * 7.85e-3;
            string expected = Sw.F(grams, "0.00");
            Sw.SetProperty(doc, "Weight", material ? "\"SW-Mass@@" + Detailed + "@" + file + "\"" : expected + " g");
            foreach (string configuration in HasSimplified(doc) ? new[] { Simplified, Detailed } : new[] { Detailed })
            {
                Activate(doc, configuration);
                doc.EditRebuild3();
                string resolved = Sw.Resolved(doc, "Weight");
                Log.Fact("Weight in " + configuration + ": \"" + resolved + "\" (mass of " + Detailed + ": " + expected + " g)");
                if (material && !(double.TryParse((resolved ?? "").Replace(',', '.'), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double value) && Math.Abs(value - grams) < 0.006))
                {
                    Log.Warn("the link to the mass of " + Detailed + " does not resolve in " + configuration + ": the mass is written as a number");
                    Sw.SetProperty(doc, "Weight", expected);
                    material = false;
                }
            }
            Activate(doc, Detailed);
            doc.EditRebuild3();
        }

        /// <summary>
        /// The two configurations of ISO 6410: "Detaillee", the modelled thread (cosmetic thread suppressed), and
        /// "Simplifiee", the cosmetic thread (modelled thread suppressed). The active configuration (the template's)
        /// becomes "Detaillee". Suppression states are set for a named configuration: with swThisConfiguration, right
        /// after AddConfiguration2, they went to "Detaillee" (seen on a reopened copy). Each configuration is checked
        /// by its volume. A wrong "Simplifiee" is deleted (returns false); a wrong "Detaillee" stops the run.
        /// "Detaillee" is left active.
        /// </summary>
        public static bool Configurations(IModelDoc2 doc, IFeature cosmetic, IList<IFeature> modelled, double detailedMm3, double simplifiedMm3)
        {
            IPartDoc part = (IPartDoc)doc;
            IConfiguration active = (IConfiguration)doc.GetActiveConfiguration();
            string template = active.Name;
            active.Name = Detailed;
            Sw.Require(((IConfiguration)doc.GetActiveConfiguration()).Name == Detailed, "Could not rename the configuration " + template + ".");
            Sw.Require(doc.ConfigurationManager.AddConfiguration2(Simplified, "", "", 0, "", "Représentation simplifiée ISO 6410", true) != null,
                "The configuration " + Simplified + " was not created.");
            Activate(doc, Detailed);

            Suppress(cosmetic, true, Detailed);
            Suppress(cosmetic, false, Simplified);
            foreach (IFeature feature in modelled.Reverse())   // dependants first
            {
                Suppress(feature, true, Simplified);
            }
            foreach (IFeature feature in modelled)
            {
                Suppress(feature, false, Detailed);
            }

            bool simplifiedOk = Measure(doc, Simplified, cosmetic, modelled) is double s && Math.Abs(s - simplifiedMm3) <= 0.01;
            double detailed = Measure(doc, Detailed, cosmetic, modelled) ?? double.NaN;
            if (!State(cosmetic, Detailed).EndsWith(" suppressed"))
            {
                // Seen on the nut: the named suppression did not hold; done again in the active configuration.
                cosmetic.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature, (int)swInConfigurationOpts_e.swThisConfiguration, null);
                doc.ForceRebuild3(false);
                Log.Info(Detailed + ", suppressed in the active configuration: " + State(cosmetic, Detailed) + "; " + Simplified + ": " + State(cosmetic, Simplified));
                if (!State(cosmetic, Detailed).EndsWith(" suppressed"))
                {
                    Log.Warn("the cosmetic thread stays shown in " + Detailed + " (display only, no effect on the geometry)");
                }
            }
            Sw.Require(Math.Abs(detailed - detailedMm3) <= 0.01, Detailed + ": volume " + Sw.F(detailed, "0.00") + " mm3, expected "
                + Sw.F(detailedMm3, "0.00") + ".");
            if (!simplifiedOk)
            {
                Log.Warn(Simplified + " does not have the volume of the part without the modelled thread (" + Sw.F(simplifiedMm3, "0.00")
                    + " mm3): it is deleted, the part keeps " + Detailed + " only");
                Sw.Require(doc.DeleteConfiguration2(Simplified), "Could not delete " + Simplified + ".");
            }
            Sw.Require(((IConfiguration)doc.GetActiveConfiguration()).Name == Detailed, Detailed + " is not active.");
            Log.Fact("configurations: " + string.Join(", ", Sw.Items<string>(doc.GetConfigurationNames())) + "; " + Detailed + " active");
            return simplifiedOk;
        }

        public static bool HasSimplified(IModelDoc2 doc) => Sw.Items<string>(doc.GetConfigurationNames()).Contains(Simplified);

        /// <summary>Makes the configuration active (ShowConfiguration2 returns false for the one already active).</summary>
        public static void Activate(IModelDoc2 doc, string configuration)
        {
            if (((IConfiguration)doc.GetActiveConfiguration()).Name != configuration)
            {
                Sw.Require(doc.ShowConfiguration2(configuration), "Could not activate " + configuration + ".");
            }
            Sw.Require(((IConfiguration)doc.GetActiveConfiguration()).Name == configuration, configuration + " is not active.");
        }

        /// <summary>The suppression state of the feature in a configuration ("suppressed" or "active").</summary>
        private static string State(IFeature feature, string configuration)
        {
            object result = feature.IsSuppressed2((int)swInConfigurationOpts_e.swSpecifyConfiguration, new[] { configuration });
            bool[] states = result as bool[] ?? Sw.Items<object>(result).Select(Convert.ToBoolean).ToArray();
            return feature.Name + (states.Length == 1 ? (states[0] ? " suppressed" : " active") : " ?");
        }

        private static void Suppress(IFeature feature, bool suppress, string configuration)
        {
            Sw.Require(feature.SetSuppression2((int)(suppress ? swFeatureSuppressionAction_e.swSuppressFeature : swFeatureSuppressionAction_e.swUnSuppressFeature),
                (int)swInConfigurationOpts_e.swSpecifyConfiguration, new[] { configuration }),
                "Could not " + (suppress ? "suppress " : "unsuppress ") + feature.Name + " in " + configuration + ".");
        }

        /// <summary>Shows the configuration, rebuilds, logs the suppression states and returns the volume (mm3).</summary>
        private static double? Measure(IModelDoc2 doc, string configuration, IFeature cosmetic, IEnumerable<IFeature> modelled)
        {
            Activate(doc, configuration);
            doc.ForceRebuild3(false);
            double volume = Sw.Volume(Sw.SolidBody((IPartDoc)doc)) * 1e9;
            Log.Fact(configuration + ": volume " + Sw.F(volume, "0.00") + " mm3; " + string.Join(", ",
                new[] { cosmetic }.Concat(modelled).Select(f => State(f, configuration))));
            return volume;
        }
    }
}
