using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace BoltDemo
{
    /// <summary>A step did not give the expected result: the run stops.</summary>
    internal sealed class DemoException : Exception
    {
        public DemoException(string message) : base(message) { }
    }

    internal static class Log
    {
        public static void Step(string text) => Console.WriteLine("== " + text);
        public static void Info(string text) => Console.WriteLine("   " + text);
        public static void Fact(string text) => Console.WriteLine("   [read back] " + text);
        public static void Warn(string text) => Console.WriteLine("   WARNING: " + text);
    }

    /// <summary>Small helpers over the SOLIDWORKS API. Lengths in metres, as the API wants them.</summary>
    internal static class Sw
    {
        public const double Mm = 0.001;

        public static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new DemoException(message);
            }
        }

        public static bool Near(double a, double b, double tolerance = 1e-7) => Math.Abs(a - b) <= tolerance;

        public static T[] Items<T>(object comArray) => comArray is object[] array ? array.Cast<T>().ToArray() : new T[0];

        public static string F(double value, string format = "0.###") => value.ToString(format, CultureInfo.InvariantCulture);

        /// <summary>Metres to a millimetre string.</summary>
        public static string M(double metres) => F(metres * 1000.0);

        // ---- documents ----

        public static IModelDoc2 NewDocument(ISldWorks app, swUserPreferenceStringValue_e templatePreference, string what)
        {
            string template = app.GetUserPreferenceStringValue((int)templatePreference);
            IModelDoc2 doc = (IModelDoc2)app.NewDocument(template, 0, 0, 0);
            Require(doc != null, "ISldWorks.NewDocument failed for the " + what + " template " + template + ".");
            Log.Info(what + " template: " + template);
            return doc;
        }

        public static void SaveAs(IModelDoc2 doc, string path)
        {
            int errors = 0;
            int warnings = 0;
            bool ok = doc.Extension.SaveAs3(path, (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref errors, ref warnings);
            Require(ok && errors == 0, "Save As " + path + " failed (errors " + errors + ", warnings " + warnings + ").");
            Log.Info("saved " + path + (warnings != 0 ? " (warnings " + warnings + ")" : ""));
        }

        public static void Save(IModelDoc2 doc)
        {
            int errors = 0;
            int warnings = 0;
            bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref errors, ref warnings);
            Require(ok && errors == 0, "Save " + doc.GetPathName() + " failed (errors " + errors + ", warnings " + warnings + ").");
            Log.Info("saved " + doc.GetPathName() + (warnings != 0 ? " (warnings " + warnings + ")" : ""));
        }

        public static void Close(ISldWorks app, IModelDoc2 doc) => app.CloseDoc(doc.GetTitle());

        public static ICustomPropertyManager FileProperties(IModelDoc2 doc) => ((IModelDocExtension)doc.Extension).get_CustomPropertyManager("");

        public static void SetProperty(IModelDoc2 doc, string name, string value)
        {
            int result = FileProperties(doc).Add3(name, (int)swCustomInfoType_e.swCustomInfoText, value,
                (int)swCustomPropertyAddOption_e.swCustomPropertyReplaceValue);
            Require(result == (int)swCustomInfoAddResult_e.swCustomInfoAddResult_AddedOrChanged,
                "ICustomPropertyManager.Add3(\"" + name + "\") returned " + result + ".");
        }

        public static string Resolved(IModelDoc2 doc, string name)
        {
            FileProperties(doc).Get6(name, false, out string _, out string resolved, out bool _, out bool _);
            return resolved;
        }

        // ---- features and geometry ----

        /// <summary>The reference planes of a new part or assembly in tree order: Front (XY), Top (XZ), Right (YZ).</summary>
        public static IFeature[] DefaultPlanes(IModelDoc2 doc)
        {
            List<IFeature> planes = new List<IFeature>();
            IFeature feature = (IFeature)doc.FirstFeature();
            while (feature != null && planes.Count < 3)
            {
                if (feature.GetTypeName2() == "RefPlane")
                {
                    planes.Add(feature);
                }
                feature = (IFeature)feature.GetNextFeature();
            }
            Require(planes.Count == 3, "The template has " + planes.Count + " reference planes, expected 3.");
            return planes.ToArray();
        }

        public static IFeature Origin(IModelDoc2 doc)
        {
            IFeature feature = (IFeature)doc.FirstFeature();
            while (feature != null)
            {
                if (feature.GetTypeName2() == "OriginProfileFeature")
                {
                    return feature;
                }
                feature = (IFeature)feature.GetNextFeature();
            }
            throw new DemoException("No origin in the template.");
        }

        public static IBody2 SolidBody(IPartDoc part)
        {
            IBody2[] bodies = Items<IBody2>(part.GetBodies2((int)swBodyType_e.swSolidBody, true));
            Require(bodies.Length == 1, "Expected 1 solid body, found " + bodies.Length + ".");
            return bodies[0];
        }

        public static double Volume(IBody2 body) => ((double[])body.GetMassProperties(1.0))[3];

        public static double[] Box(IBody2 body) => (double[])body.GetBodyBox();

        public static string DescribeBox(double[] b) =>
            "x " + M(b[0]) + ".." + M(b[3]) + ", y " + M(b[1]) + ".." + M(b[4]) + ", z " + M(b[2]) + ".." + M(b[5]);

        public static double[] Point(object vertex) => (double[])((IVertex)vertex).GetPoint();

        /// <summary>Circular edges whose centre and radius pass the test (centre x, y, z, radius).</summary>
        public static IEdge[] CircleEdges(IBody2 body, Func<double[], bool> test)
        {
            List<IEdge> found = new List<IEdge>();
            foreach (IEdge edge in Items<IEdge>(body.GetEdges()))
            {
                ICurve curve = (ICurve)edge.GetCurve();
                if (curve.IsCircle())
                {
                    double[] p = (double[])curve.CircleParams;
                    if (test(new[] { p[0], p[1], p[2], p[6] }))
                    {
                        found.Add(edge);
                    }
                }
            }
            return found.ToArray();
        }

        public static IEdge CircleEdge(IBody2 body, double y, double radius, string what)
        {
            IEdge[] edges = CircleEdges(body, c => Near(c[0], 0, 1e-6) && Near(c[2], 0, 1e-6) && Near(c[1], y, 1e-6) && Near(c[3], radius, 1e-6));
            Require(edges.Length == 1, "Expected 1 circular edge for " + what + ", found " + edges.Length + ".");
            return edges[0];
        }

        /// <summary>Straight edges whose two ends pass the test.</summary>
        public static IEdge[] LineEdges(IBody2 body, Func<double[], double[], bool> test)
        {
            List<IEdge> found = new List<IEdge>();
            foreach (IEdge edge in Items<IEdge>(body.GetEdges()))
            {
                if (((ICurve)edge.GetCurve()).IsLine() && edge.GetStartVertex() != null && edge.GetEndVertex() != null
                    && test(Point(edge.GetStartVertex()), Point(edge.GetEndVertex())))
                {
                    found.Add(edge);
                }
            }
            return found.ToArray();
        }

        public static IFace2[] PlanarFaces(IBody2 body, double ny, double y)
        {
            return Items<IFace2>(body.GetFaces()).Where(f =>
            {
                ISurface s = (ISurface)f.GetSurface();
                if (!s.IsPlane())
                {
                    return false;
                }
                double[] n = (double[])f.Normal;
                double[] b = (double[])f.GetBox();
                return Near(n[1], ny, 1e-9) && Near(b[1], y, 1e-7) && Near(b[4], y, 1e-7);
            }).ToArray();
        }

        public static void SelectEdges(IModelDoc2 doc, IEnumerable<IEdge> edges)
        {
            doc.ClearSelection2(true);
            bool append = false;
            foreach (IEdge edge in edges)
            {
                Require(((IEntity)edge).Select4(append, null), "Could not select an edge.");
                append = true;
            }
        }

        // ---- sketches ----

        public static ISketch BeginSketch(IModelDoc2 doc, IFeature plane)
        {
            doc.ClearSelection2(true);
            Require(plane.Select2(false, 0), "Could not select the plane " + plane.Name + ".");
            doc.SketchManager.InsertSketch(true);
            ISketch sketch = doc.SketchManager.ActiveSketch;
            Require(sketch != null, "The sketch on " + plane.Name + " was not created.");
            return sketch;
        }

        /// <summary>A closed polygon in sketch coordinates (millimetres), one line per side; with
        /// <paramref name="closeWithCenterline"/> the last side (back to the first point) is the revolve axis.</summary>
        public static void Polygon(IModelDoc2 doc, ISketch sketch, double[][] points, bool closeWithCenterline = false)
        {
            ISketchManager sketches = doc.SketchManager;
            sketches.AddToDB = true;
            for (int i = 0; i < points.Length; i++)
            {
                double[] a = points[i];
                double[] b = points[(i + 1) % points.Length];
                bool axis = closeWithCenterline && i == points.Length - 1;
                ISketchSegment segment = axis
                    ? sketches.CreateCenterLine(a[0] * Mm, a[1] * Mm, 0, b[0] * Mm, b[1] * Mm, 0)
                    : sketches.CreateLine(a[0] * Mm, a[1] * Mm, 0, b[0] * Mm, b[1] * Mm, 0);
                Require(segment != null, "A sketch line was not created.");
            }
            sketches.AddToDB = false;
            MergeCoincidentPoints(doc, sketch);
        }

        public static void Centerline(IModelDoc2 doc, double x1, double y1, double x2, double y2)
        {
            ISketchManager sketches = doc.SketchManager;
            sketches.AddToDB = true;
            Require(sketches.CreateCenterLine(x1 * Mm, y1 * Mm, 0, x2 * Mm, y2 * Mm, 0) != null, "The centerline was not created.");
            sketches.AddToDB = false;
        }

        /// <summary>Checks the volume of the single body against an expected value in mm3.</summary>
        public static double CheckVolume(IPartDoc part, string stage, double expectedMm3, double toleranceMm3)
        {
            double volume = Volume(SolidBody(part)) * 1e9;
            Log.Fact(stage + ": volume " + F(volume, "0.00") + " mm3 (expected " + F(expectedMm3, "0.00") + ")");
            Require(Math.Abs(volume - expectedMm3) <= toleranceMm3, stage + ": volume " + F(volume, "0.00") + " mm3, expected "
                + F(expectedMm3, "0.00") + " +/- " + F(toleranceMm3) + ".");
            return volume;
        }

        /// <summary>Closes the sketch, names it, and makes it fully defined (relations and dimensions from the origin).</summary>
        public static IFeature EndSketch(IModelDoc2 doc, ISketch sketch, string name)
        {
            ISketchManager sketches = doc.SketchManager;
            // Datums: the origin, selected with mark 6 (horizontal 2 | vertical 4), as in the API help example.
            ISketchPoint origin = Items<ISketchPoint>(((ISketch)Origin(doc).GetSpecificFeature2()).GetSketchPoints2()).Single();
            ISelectData data = (ISelectData)((ISelectionMgr)doc.SelectionManager).CreateSelectData();
            data.Mark = 6;
            doc.ClearSelection2(true);
            Require(origin.Select4(false, (SelectData)data), "Could not select the origin as the dimension datum.");
            int all = 1 | 2 | 4 | 8 | 16 | 32 | 64 | 128 | 256 | 512;
            // Schemes 1 = baseline; placements 0 = above / right of the sketch (values of the API help).
            int status = sketches.FullyDefineSketch(true, true, all, true,
                (int)swAutodimScheme_e.swAutodimSchemeBaseline, null,
                (int)swAutodimScheme_e.swAutodimSchemeBaseline, null, 0, 0);
            doc.ClearSelection2(true);
            sketches.InsertSketch(true);
            IFeature feature = (IFeature)sketch;
            feature.Name = name;
            int constrained = sketch.GetConstrainedStatus();
            if (constrained == (int)swConstrainedStatus_e.swFullyConstrained)
            {
                Log.Fact(name + ": fully defined");
            }
            else
            {
                Log.Warn(name + " is " + (swConstrainedStatus_e)constrained + " (FullyDefineSketch returned " + status + ")");
            }
            return feature;
        }

        // ---- solid features, checked by the volume ----

        public static IFeature Revolve(IModelDoc2 doc, IFeature sketch, bool cut, string name)
        {
            doc.ClearSelection2(true);
            Require(sketch.Select2(false, 0), "Could not select " + sketch.Name + ".");
            IFeature feature = doc.FeatureManager.FeatureRevolve2(true, true, false, cut, false, false,
                (int)swEndConditions_e.swEndCondBlind, 0, 2 * Math.PI, 0, false, false, 0, 0, 0, 0, 0, true, false, true);
            Require(feature != null, "The revolve " + name + " failed.");
            feature.Name = name;
            return feature;
        }

        public static IFeature Fillet(IModelDoc2 doc, IEnumerable<IEdge> edges, double radius, string name)
        {
            SelectEdges(doc, edges);
            int options = (int)(swFeatureFilletOptions_e.swFeatureFilletPropagate | swFeatureFilletOptions_e.swFeatureFilletUniformRadius
                | swFeatureFilletOptions_e.swFeatureFilletAttachEdges | swFeatureFilletOptions_e.swFeatureFilletKeepFeatures);
            object result = doc.FeatureManager.FeatureFillet3(options, radius, 0, 0, (int)swFeatureFilletType_e.swFeatureFilletType_Simple,
                0, 0, null, null, null, null, null, null, null);
            IFeature feature = result as IFeature;
            Require(feature != null, "The fillet " + name + " (R" + M(radius) + ") failed.");
            feature.Name = name;
            doc.ClearSelection2(true);
            return feature;
        }

        public static void Delete(IModelDoc2 doc, IFeature feature)
        {
            doc.ClearSelection2(true);
            feature.Select2(false, 0);
            doc.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);
            doc.ClearSelection2(true);
        }

        /// <summary>The first material found, as "database|name" pairs, applied to every configuration. True when one was applied.</summary>
        public static bool SetMaterial(IPartDoc part, string[] candidates)
        {
            IModelDoc2 doc = (IModelDoc2)part;
            string[] configurations = Items<string>(doc.GetConfigurationNames());
            foreach (string candidate in candidates)
            {
                string[] pair = candidate.Split('|');
                foreach (string configuration in configurations)
                {
                    part.SetMaterialPropertyName2(configuration, pair[0], pair[1]);
                }
                string[] found = configurations.Select(c => part.GetMaterialPropertyName2(c, out string _)).ToArray();
                if (found.All(m => m == pair[1]))
                {
                    part.GetMaterialPropertyName2(configurations[0], out string database);
                    Log.Fact("material \"" + pair[1] + "\" from \"" + database + "\" in " + string.Join(", ", configurations));
                    return true;
                }
            }
            Log.Warn("none of the materials " + string.Join(" / ", candidates) + " was found in the SOLIDWORKS material library");
            return false;
        }

        /// <summary>Lines created one by one can leave two sketch points at the same place: merge them.</summary>
        public static void MergeCoincidentPoints(IModelDoc2 doc, ISketch sketch)
        {
            ISketchPoint[] points = Items<ISketchPoint>(sketch.GetSketchPoints2());
            int merged = 0;
            for (int i = 0; i < points.Length; i++)
            {
                for (int j = i + 1; j < points.Length; j++)
                {
                    if (Near(points[i].X, points[j].X, 1e-9) && Near(points[i].Y, points[j].Y, 1e-9))
                    {
                        doc.ClearSelection2(true);
                        if (points[i].Select4(false, null) && points[j].Select4(true, null))
                        {
                            doc.SketchAddConstraints("sgMERGEPOINTS");
                            merged++;
                        }
                    }
                }
            }
            doc.ClearSelection2(true);
            int after = Items<ISketchPoint>(sketch.GetSketchPoints2()).Length;
            if (merged > 0)
            {
                Log.Info("merged " + merged + " pairs of coincident sketch points (" + points.Length + " -> " + after + " points)");
            }
        }

        public static double Mass(IModelDoc2 doc)
        {
            IMassProperty mass = (IMassProperty)doc.Extension.CreateMassProperty();
            return mass == null ? 0 : mass.Mass;
        }

        /// <summary>The cosmetic threads of the FeatureManager tree, top-level features and their sub-features (a cosmetic
        /// thread is listed under the feature that made its face), with the name of the feature they are under.</summary>
        public static List<(IFeature Thread, string Under)> CosmeticThreads(IModelDoc2 doc)
        {
            List<(IFeature, string)> found = new List<(IFeature, string)>();
            for (IFeature feature = (IFeature)doc.FirstFeature(); feature != null; feature = (IFeature)feature.GetNextFeature())
            {
                if (feature.GetDefinition() is ICosmeticThreadFeatureData)
                {
                    found.Add((feature, "(top level)"));
                }
                for (IFeature sub = (IFeature)feature.GetFirstSubFeature(); sub != null; sub = (IFeature)sub.GetNextSubFeature())
                {
                    if (sub.GetDefinition() is ICosmeticThreadFeatureData)
                    {
                        found.Add((sub, feature.Name));
                    }
                }
            }
            return found;
        }
    }
}
