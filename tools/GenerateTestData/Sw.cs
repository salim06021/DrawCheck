using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace GenerateTestData
{
    /// <summary>A step did not give the expected result: generation stops.</summary>
    internal sealed class GenerationException : Exception
    {
        public GenerationException(string message) : base(message) { }
    }

    internal static class Log
    {
        public static void Step(string text) => Console.WriteLine("== " + text);
        public static void Info(string text) => Console.WriteLine("   " + text);
        public static void Fact(string text) => Console.WriteLine("   [read back] " + text);
    }

    /// <summary>An annotation of a drawing, with where it is.</summary>
    internal sealed class PlacedAnnotation
    {
        public string Sheet;
        public string View;          // empty for the sheet itself
        public IAnnotation Annotation;
        public bool IsDimension;

        public string Describe()
        {
            string where = Sheet + (View.Length == 0 ? "" : " / " + View);
            string text = Annotation.GetSpecificAnnotation() is INote note ? " \"" + note.GetText() + "\"" : "";
            return "type " + Annotation.GetType() + " " + Annotation.GetName() + text + " (" + where + ")";
        }
    }

    internal static class Sw
    {
        public const double Tolerance = 1e-7;

        public static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new GenerationException(message);
            }
        }

        public static bool Near(double a, double b, double tolerance = Tolerance) => Math.Abs(a - b) <= tolerance;

        public static T[] Items<T>(object comArray)
        {
            return comArray is object[] array ? array.Cast<T>().ToArray() : new T[0];
        }

        public static IFeature FirstFeatureOfType(IModelDoc2 doc, string typeName)
        {
            IFeature feature = (IFeature)doc.FirstFeature();
            while (feature != null)
            {
                if (feature.GetTypeName2() == typeName)
                {
                    return feature;
                }
                feature = (IFeature)feature.GetNextFeature();
            }
            return null;
        }

        public static IFeature Feature(IModelDoc2 part, string name) => (IFeature)((IPartDoc)part).FeatureByName(name);

        public static List<IDisplayDimension> DisplayDimensions(IFeature feature)
        {
            List<IDisplayDimension> list = new List<IDisplayDimension>();
            object current = feature.GetFirstDisplayDimension();
            while (current != null)
            {
                list.Add((IDisplayDimension)current);
                current = feature.GetNextDisplayDimension(current);
            }
            return list;
        }

        /// <summary>Model value of a display dimension, in metres.</summary>
        public static double Value(IDisplayDimension displayDimension)
        {
            IDimension dimension = (IDimension)displayDimension.GetDimension2(0);
            double[] values = (double[])dimension.GetSystemValue3((int)swInConfigurationOpts_e.swThisConfiguration, null);
            return values[0];
        }

        public static string FullName(IDisplayDimension displayDimension) => ((IDimension)displayDimension.GetDimension2(0)).FullName;

        public static string Mm(double metres) => (metres * 1000.0).ToString("0.###", CultureInfo.InvariantCulture);

        public static IBody2 SolidBody(IPartDoc part)
        {
            IBody2[] bodies = Items<IBody2>(part.GetBodies2((int)swBodyType_e.swSolidBody, true));
            Require(bodies.Length == 1, "Expected 1 solid body, found " + bodies.Length + ".");
            return bodies[0];
        }

        public static double Volume(IBody2 body) => ((double[])body.GetMassProperties(1.0))[3];

        public static double[] Point(object vertex) => (double[])((IVertex)vertex).GetPoint();

        /// <summary>Straight edges whose two ends satisfy the test.</summary>
        public static IEdge LineEdge(IEnumerable<IEdge> edges, Func<double[], double[], bool> test, string what)
        {
            List<IEdge> found = new List<IEdge>();
            foreach (IEdge edge in edges)
            {
                if (!((ICurve)edge.GetCurve()).IsLine())
                {
                    continue;
                }
                if (test(Point(edge.GetStartVertex()), Point(edge.GetEndVertex())))
                {
                    found.Add(edge);
                }
            }
            Require(found.Count == 1, "Expected 1 edge for " + what + ", found " + found.Count + ".");
            return found[0];
        }

        /// <summary>Circular edges: centre x, y, z and radius.</summary>
        public static List<Tuple<IEdge, double[]>> CircleEdges(IBody2 body)
        {
            List<Tuple<IEdge, double[]>> list = new List<Tuple<IEdge, double[]>>();
            foreach (IEdge edge in Items<IEdge>(body.GetEdges()))
            {
                ICurve curve = (ICurve)edge.GetCurve();
                if (curve.IsCircle())
                {
                    double[] p = (double[])curve.CircleParams;
                    list.Add(Tuple.Create(edge, new[] { p[0], p[1], p[2], p[6] }));
                }
            }
            return list;
        }

        public static IModelDoc2 Open(ISldWorks app, string path, swDocumentTypes_e type)
        {
            int errors = 0;
            int warnings = 0;
            IModelDoc2 doc = app.OpenDoc6(path, (int)type, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref errors, ref warnings);
            Require(doc != null, "Could not open " + path + " (errors " + errors + ", warnings " + warnings + ").");
            Log.Info("opened " + path + (warnings != 0 ? " (warnings " + warnings + ")" : ""));
            return doc;
        }

        public static void SaveAs(IModelDoc2 doc, string path, bool copy)
        {
            int errors = 0;
            int warnings = 0;
            int options = (int)swSaveAsOptions_e.swSaveAsOptions_Silent | (copy ? (int)swSaveAsOptions_e.swSaveAsOptions_Copy : 0);
            bool ok = doc.Extension.SaveAs3(path, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, options, null, null, ref errors, ref warnings);
            Require(ok && errors == 0, "Save As " + path + " failed (errors " + errors + ", warnings " + warnings + ").");
            Log.Info((copy ? "saved a copy as " : "saved as ") + path + (warnings != 0 ? " (warnings " + warnings + ")" : ""));
        }

        public static void Save(IModelDoc2 doc)
        {
            int errors = 0;
            int warnings = 0;
            bool ok = doc.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref errors, ref warnings);
            Require(ok && errors == 0, "Save " + doc.GetPathName() + " failed (errors " + errors + ", warnings " + warnings + ").");
            Log.Info("saved " + doc.GetPathName() + (warnings != 0 ? " (warnings " + warnings + ")" : ""));
        }

        public static void Close(ISldWorks app, IModelDoc2 doc)
        {
            app.CloseDoc(doc.GetTitle());
        }

        public static ICustomPropertyManager FileProperties(IModelDoc2 doc) => ((IModelDocExtension)doc.Extension).get_CustomPropertyManager("");

        public static void SetProperty(ICustomPropertyManager properties, string name, string value)
        {
            int result = properties.Add3(name, (int)swCustomInfoType_e.swCustomInfoText, value,
                (int)swCustomPropertyAddOption_e.swCustomPropertyReplaceValue);
            Require(result == (int)swCustomInfoAddResult_e.swCustomInfoAddResult_AddedOrChanged,
                "ICustomPropertyManager.Add3(\"" + name + "\") returned " + result + ".");
        }

        public static void DeleteProperty(ICustomPropertyManager properties, string name)
        {
            if (Array.IndexOf(Items<string>(properties.GetNames()), name) < 0)
            {
                return;
            }
            int result = properties.Delete2(name);
            Require(result == (int)swCustomInfoDeleteResult_e.swCustomInfoDeleteResult_OK,
                "ICustomPropertyManager.Delete2(\"" + name + "\") returned " + result + ".");
        }

        /// <summary>Reads a property back: "missing", or raw and evaluated value.</summary>
        public static string DescribeProperty(ICustomPropertyManager properties, string name)
        {
            if (Array.IndexOf(Items<string>(properties.GetNames()), name) < 0)
            {
                return name + ": missing";
            }
            properties.Get6(name, false, out string raw, out string resolved, out bool wasResolved, out bool _);
            return name + ": raw \"" + raw + "\", evaluated \"" + resolved + "\"" + (wasResolved ? "" : " (not evaluated)");
        }

        public static string Resolved(ICustomPropertyManager properties, string name)
        {
            properties.Get6(name, false, out string _, out string resolved, out bool _, out bool _);
            return resolved;
        }

        public static string Raw(ICustomPropertyManager properties, string name)
        {
            properties.Get6(name, false, out string raw, out string _, out bool _, out bool _);
            return raw;
        }

        /// <summary>Every annotation of the drawing, read the way DrawCheck reads them
        /// (IDrawingDoc.GetViews, then IView.GetDisplayDimensions and IView.GetAnnotations).</summary>
        public static List<PlacedAnnotation> Annotations(IDrawingDoc drawing)
        {
            List<PlacedAnnotation> list = new List<PlacedAnnotation>();
            foreach (object[] sheetViews in Items<object[]>(drawing.GetViews()))
            {
                string sheet = ((IView)sheetViews[0]).GetName2();
                for (int i = 0; i < sheetViews.Length; i++)
                {
                    IView view = (IView)sheetViews[i];
                    string viewName = i == 0 ? "" : view.GetName2();
                    foreach (IDisplayDimension dim in Items<IDisplayDimension>(view.GetDisplayDimensions()))
                    {
                        list.Add(new PlacedAnnotation { Sheet = sheet, View = viewName, Annotation = (IAnnotation)dim.GetAnnotation(), IsDimension = true });
                    }
                    foreach (IAnnotation annotation in Items<IAnnotation>(view.GetAnnotations()))
                    {
                        if (annotation.GetType() != (int)swAnnotationType_e.swDisplayDimension)
                        {
                            list.Add(new PlacedAnnotation { Sheet = sheet, View = viewName, Annotation = annotation, IsDimension = false });
                        }
                    }
                }
            }
            return list;
        }

        /// <summary>Upper case, accents removed, spaces collapsed: to look for a keyword.</summary>
        public static string Normalize(string text)
        {
            string decomposed = (text ?? "").Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder();
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(char.IsWhiteSpace(c) ? ' ' : char.ToUpperInvariant(c));
                }
            }
            return string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
