using System;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace GenerateTestData
{
    /// <summary>The 5 parts of TEST_DRAWINGS.md, in testdata/models.</summary>
    internal sealed class Parts
    {
        public const string Plate = "TD_Plate.SLDPRT";
        public const string NoProps = "TD_Plate_NoProps.SLDPRT";
        public const string Underdefined = "TD_Plate_Underdefined.SLDPRT";
        public const string Dangling = "TD_Plate_Dangling.SLDPRT";
        public const string AllErrors = "TD_Plate_AllErrors.SLDPRT";
        public static readonly string[] All = { Plate, NoProps, Underdefined, Dangling, AllErrors };

        // English SOLIDWORKS names, forced whatever the language of SOLIDWORKS.
        public const string Configuration = "Default";
        public const string Sketch1 = "Sketch1";
        public const string Extrude = "Boss-Extrude1";
        public const string Sketch2 = "Sketch2";
        public const string Hole = "Hole";

        public const double Length = 0.100;
        public const double Height = 0.060;
        public const double Thickness = 0.010;
        public const double HoleDiameter = 0.010;
        public const double HoleOffset = 0.020;

        public static readonly double PlateVolume = Length * Height * Thickness;
        public static readonly double DrilledVolume = PlateVolume - Math.PI * HoleDiameter * HoleDiameter / 4 * Thickness;

        private readonly ISldWorks _app;
        private readonly string _folder;

        public Parts(ISldWorks app, string folder)
        {
            _app = app;
            _folder = folder;
        }

        public string PathOf(string file) => Path.Combine(_folder, file);

        public void BuildAll()
        {
            Log.Step("Part " + Plate);
            IModelDoc2 doc = BuildPlate();
            foreach (string copy in new[] { NoProps, Underdefined, Dangling, AllErrors })
            {
                Sw.SaveAs(doc, PathOf(copy), copy: true);
            }
            Sw.Close(_app, doc);

            ModifyCopy(NoProps, removeProperties: true, removeDimension60: false);
            ModifyCopy(Underdefined, removeProperties: false, removeDimension60: true);
            ModifyCopy(Dangling, removeProperties: false, removeDimension60: false);
            ModifyCopy(AllErrors, removeProperties: true, removeDimension60: true);
        }

        private IModelDoc2 BuildPlate()
        {
            string template = _app.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplatePart);
            Log.Info("part template: " + template);
            IModelDoc2 doc = (IModelDoc2)_app.NewDocument(template, 0, 0, 0);
            Sw.Require(doc != null, "ISldWorks.NewDocument failed for the part template " + template + ".");
            IPartDoc part = (IPartDoc)doc;

            string[] configurations = Sw.Items<string>(doc.GetConfigurationNames());
            Sw.Require(configurations.Length == 1, "The part template has " + configurations.Length + " configurations, expected 1.");
            IConfiguration configuration = (IConfiguration)doc.ConfigurationManager.ActiveConfiguration;
            if (configuration.Name != Configuration)
            {
                Log.Info("configuration \"" + configuration.Name + "\" renamed \"" + Configuration + "\"");
                configuration.Name = Configuration;
            }

            // Sketch1: 100 x 60 rectangle on the Front Plane, one corner on the origin.
            IFeature frontPlane = Sw.FirstFeatureOfType(doc, "RefPlane");
            Sw.Require(frontPlane != null, "No reference plane in the part template.");
            Log.Info("sketch plane: first plane of the tree, \"" + frontPlane.Name + "\"");
            IFeature origin = Sw.FirstFeatureOfType(doc, "OriginProfileFeature");
            Sw.Require(origin != null, "No origin in the part template.");
            ISketchPoint originPoint = Sw.Items<ISketchPoint>(((ISketch)origin.GetSpecificFeature2()).GetSketchPoints2()).Single();

            ISketchManager sketches = doc.SketchManager;
            doc.ClearSelection2(true);
            Sw.Require(frontPlane.Select2(false, 0), "Could not select the front plane.");
            sketches.InsertSketch(true);
            ISketch sketch1 = sketches.ActiveSketch;
            Sw.Require(sketch1 != null, "Sketch1 was not created.");
            sketches.AddToDB = true;
            ISketchLine[] lines = Sw.Items<ISketchSegment>(sketches.CreateCornerRectangle(0, 0, 0, Length, Height, 0)).OfType<ISketchLine>().ToArray();
            sketches.AddToDB = false;
            Sw.Require(lines.Length == 4, "The rectangle has " + lines.Length + " lines, expected 4.");

            ISketchLine bottom = lines.Single(l => Sw.Near(Y(l.GetStartPoint2()), 0) && Sw.Near(Y(l.GetEndPoint2()), 0));
            ISketchLine left = lines.Single(l => Sw.Near(X(l.GetStartPoint2()), 0) && Sw.Near(X(l.GetEndPoint2()), 0));
            ISketchPoint corner = new[] { (ISketchPoint)bottom.GetStartPoint2(), (ISketchPoint)bottom.GetEndPoint2() }
                .Single(p => Sw.Near(p.X, 0) && Sw.Near(p.Y, 0));

            doc.ClearSelection2(true);
            Sw.Require(corner.Select4(false, null) && originPoint.Select4(true, null), "Could not select the corner and the origin.");
            doc.SketchAddConstraints("sgCOINCIDENT");

            doc.ClearSelection2(true);
            Sw.Require(((ISketchSegment)bottom).Select4(false, null), "Could not select the bottom line.");
            Sw.Require(doc.AddDimension2(Length / 2, -0.015, 0) != null, "Dimension 100 was not created.");
            doc.ClearSelection2(true);
            Sw.Require(((ISketchSegment)left).Select4(false, null), "Could not select the left line.");
            Sw.Require(doc.AddDimension2(-0.015, Height / 2, 0) != null, "Dimension 60 was not created.");
            doc.ClearSelection2(true);
            sketches.InsertSketch(true);
            IFeature sketch1Feature = (IFeature)sketch1;
            sketch1Feature.Name = Sketch1;
            RequireFullyDefined(sketch1Feature);

            // Boss extrude 10 mm.
            doc.ClearSelection2(true);
            Sw.Require(sketch1Feature.Select2(false, 0), "Could not select Sketch1.");
            IFeature extrude = doc.FeatureManager.FeatureExtrusion3(true, false, false,
                (int)swEndConditions_e.swEndCondBlind, 0, Thickness, 0, false, false, false, false, 0, 0,
                false, false, false, false, true, true, true, (int)swStartConditions_e.swStartSketchPlane, 0, false);
            Sw.Require(extrude != null, "The boss extrude failed.");
            extrude.Name = Extrude;

            IBody2 body = Sw.SolidBody(part);
            double[] box = (double[])body.GetBodyBox();
            Log.Fact("body box (mm): x " + Sw.Mm(box[0]) + ".." + Sw.Mm(box[3]) + ", y " + Sw.Mm(box[1]) + ".." + Sw.Mm(box[4]) + ", z " + Sw.Mm(box[2]) + ".." + Sw.Mm(box[5]));
            Sw.Require(Sw.Near(box[0], 0) && Sw.Near(box[1], 0) && Sw.Near(box[3], Length) && Sw.Near(box[4], Height)
                && Sw.Near(box[5] - box[2], Thickness), "Unexpected body box after the extrude.");
            double frontZ = box[5];

            // Sketch2 on the front face (the planar face at max Z): circle 10 at 20 / 20 from the left and bottom edges.
            IFace2 frontFace = Sw.Items<IFace2>(body.GetFaces()).Single(f =>
            {
                double[] n = (double[])f.Normal;
                double[] b = (double[])f.GetBox();
                return Sw.Near(n[2], 1, 1e-9) && Sw.Near(b[2], frontZ) && Sw.Near(b[5], frontZ);
            });
            IEdge[] faceEdges = Sw.Items<IEdge>(frontFace.GetEdges());
            IEdge leftEdge = Sw.LineEdge(faceEdges, (a, b) => Sw.Near(a[0], 0) && Sw.Near(b[0], 0), "the left edge of the front face");
            IEdge bottomEdge = Sw.LineEdge(faceEdges, (a, b) => Sw.Near(a[1], 0) && Sw.Near(b[1], 0), "the bottom edge of the front face");

            doc.ClearSelection2(true);
            Sw.Require(((IEntity)frontFace).Select4(false, null), "Could not select the front face.");
            sketches.InsertSketch(true);
            ISketch sketch2 = sketches.ActiveSketch;
            Sw.Require(sketch2 != null, "Sketch2 was not created.");
            sketches.AddToDB = true;
            ISketchSegment circle = sketches.CreateCircleByRadius(HoleOffset, HoleOffset, 0, HoleDiameter / 2);
            sketches.AddToDB = false;
            Sw.Require(circle != null, "The circle was not created.");
            ISketchPoint centre = (ISketchPoint)((ISketchArc)circle).GetCenterPoint2();

            doc.ClearSelection2(true);
            Sw.Require(circle.Select4(false, null), "Could not select the circle.");
            Sw.Require(doc.AddDimension2(HoleOffset + 0.015, HoleOffset + 0.015, frontZ) != null, "Dimension diameter 10 was not created.");
            doc.ClearSelection2(true);
            Sw.Require(centre.Select4(false, null) && ((IEntity)leftEdge).Select4(true, null), "Could not select the centre and the left edge.");
            Sw.Require(doc.AddDimension2(HoleOffset / 2, HoleOffset + 0.012, frontZ) != null, "Dimension 20 (from the left edge) was not created.");
            doc.ClearSelection2(true);
            Sw.Require(centre.Select4(false, null) && ((IEntity)bottomEdge).Select4(true, null), "Could not select the centre and the bottom edge.");
            Sw.Require(doc.AddDimension2(HoleOffset + 0.012, HoleOffset / 2, frontZ) != null, "Dimension 20 (from the bottom edge) was not created.");
            doc.ClearSelection2(true);
            sketches.InsertSketch(true);
            IFeature sketch2Feature = (IFeature)sketch2;
            sketch2Feature.Name = Sketch2;
            RequireFullyDefined(sketch2Feature);

            // Cut Through All, renamed Hole. Direction checked with the volume.
            IFeature cut = null;
            foreach (bool reverse in new[] { false, true })
            {
                doc.ClearSelection2(true);
                Sw.Require(sketch2Feature.Select2(false, 0), "Could not select Sketch2.");
                cut = doc.FeatureManager.FeatureCut4(true, false, reverse,
                    (int)swEndConditions_e.swEndCondThroughAll, 0, Thickness, Thickness, false, false, false, false, 0, 0,
                    false, false, false, false, false, true, true, true, true, false,
                    (int)swStartConditions_e.swStartSketchPlane, 0, false, false);
                if (cut != null && Sw.Near(Sw.Volume(Sw.SolidBody(part)), DrilledVolume, 1e-10))
                {
                    break;
                }
                if (cut != null)
                {
                    Log.Info("cut with reverse=" + reverse + " removed no material: deleted, trying the other direction");
                    doc.ClearSelection2(true);
                    cut.Select2(false, 0);
                    doc.Extension.DeleteSelection2(0);
                    cut = null;
                }
            }
            Sw.Require(cut != null, "The Through All cut failed in both directions.");
            cut.Name = Hole;

            IBody2 drilled = Sw.SolidBody(part);
            Log.Fact("volume " + (Sw.Volume(drilled) * 1e9).ToString("0.###") + " mm3 (expected " + (DrilledVolume * 1e9).ToString("0.###") + ")");
            var holes = Sw.CircleEdges(drilled);
            Sw.Require(holes.Count == 2 && holes.All(h => Sw.Near(h.Item2[0], HoleOffset) && Sw.Near(h.Item2[1], HoleOffset) && Sw.Near(h.Item2[3], HoleDiameter / 2)),
                "The hole is not a diameter 10 at x 20, y 20.");
            Log.Fact("hole: 2 circular edges, centre x 20 y 20, diameter 10");

            // Every dimension marked for drawing (a feature also lists the dimensions of the sketch it absorbs).
            System.Collections.Generic.HashSet<string> marked = new System.Collections.Generic.HashSet<string>();
            foreach (IFeature feature in new[] { sketch1Feature, extrude, sketch2Feature, cut })
            {
                foreach (IDisplayDimension dim in Sw.DisplayDimensions(feature))
                {
                    if (marked.Add(Sw.FullName(dim)))
                    {
                        dim.MarkedForDrawing = true;
                        Log.Fact(Sw.FullName(dim) + " = " + Sw.Mm(Sw.Value(dim)) + " mm, marked for drawing");
                    }
                }
            }
            int markedCount = marked.Count;
            Sw.Require(markedCount == 6, "Expected 6 model dimensions (100, 60, 10, diameter 10, 20, 20), found " + markedCount + ".");

            Sw.SaveAs(doc, PathOf(Plate), copy: false);

            part.SetMaterialPropertyName2(Configuration, "", "AISI 304");
            string material = part.GetMaterialPropertyName2(Configuration, out string database);
            Sw.Require(material == "AISI 304", "Material is \"" + material + "\" after setting AISI 304.");
            Log.Fact("material \"" + material + "\" from \"" + database + "\"");

            ICustomPropertyManager properties = Sw.FileProperties(doc);
            Sw.SetProperty(properties, "Description", "Test plate");
            Sw.SetProperty(properties, "PartNo", "TD-001");
            SetMaterialProperty(doc, Plate);
            doc.EditRebuild3();
            Sw.Save(doc);

            CheckProperties(doc, Plate);
            Sw.Require(Sw.Resolved(properties, "Material") == "AISI 304", "Material evaluates to \"" + Sw.Resolved(properties, "Material") + "\", expected AISI 304.");
            return doc;
        }

        private void ModifyCopy(string file, bool removeProperties, bool removeDimension60)
        {
            Log.Step("Part " + file);
            IModelDoc2 doc = Sw.Open(_app, PathOf(file), swDocumentTypes_e.swDocPART);
            ICustomPropertyManager properties = Sw.FileProperties(doc);
            SetMaterialProperty(doc, file);
            if (removeProperties)
            {
                Sw.DeleteProperty(properties, "Description");
                Sw.SetProperty(properties, "PartNo", "");
                ((IPartDoc)doc).SetMaterialPropertyName2(Configuration, "", "");
                string material = ((IPartDoc)doc).GetMaterialPropertyName2(Configuration, out string _);
                Sw.Require(string.IsNullOrEmpty(material), "Material is still \"" + material + "\" after removing it.");
                Log.Info("deleted Description, emptied PartNo, removed the material");
            }
            if (removeDimension60)
            {
                IFeature sketch1 = Sw.Feature(doc, Sketch1);
                Sw.Require(sketch1 != null, "Sketch1 not found in " + file + ".");
                IDisplayDimension dim60 = Sw.DisplayDimensions(sketch1).Single(d => Sw.Near(Sw.Value(d), Height));
                string name = Sw.FullName(dim60);
                // Deleted while editing the sketch, as in the user interface.
                doc.ClearSelection2(true);
                Sw.Require(sketch1.Select2(false, 0), "Could not select Sketch1.");
                doc.EditSketch();
                doc.ClearSelection2(true);
                Sw.Require(((IAnnotation)dim60.GetAnnotation()).Select3(false, null), "Could not select dimension 60.");
                Sw.Require(doc.Extension.DeleteSelection2(0), "Could not delete dimension 60.");
                doc.ClearSelection2(true);
                doc.SketchManager.InsertSketch(true);
                string[] remaining = Sw.DisplayDimensions(sketch1).Select(d => Sw.Mm(Sw.Value(d))).ToArray();
                Sw.Require(remaining.Length == 1 && remaining[0] == "100", "Sketch1 dimensions after the deletion: " + string.Join(", ", remaining) + " (expected 100 only).");
                Log.Info("deleted dimension " + name + " (60); Sketch1 keeps " + string.Join(", ", remaining));
            }
            doc.EditRebuild3();
            Sw.Save(doc);

            CheckProperties(doc, file);
            if (removeProperties)
            {
                string material = Sw.Resolved(properties, "Material");
                Sw.Require(material.Length > 0 && Sw.Normalize(material).Contains("SPECIFI"),
                    "Material evaluates to \"" + material + "\", expected \"not specified\".");
            }
            else
            {
                Sw.Require(Sw.Resolved(properties, "Material") == "AISI 304", "Material evaluates to \"" + Sw.Resolved(properties, "Material") + "\", expected AISI 304.");
            }
            Sw.Close(_app, doc);
        }

        /// <summary>Material = "SW-Material@&lt;this file&gt;": a copy must point to itself, not to TD_Plate.</summary>
        private static void SetMaterialProperty(IModelDoc2 doc, string file)
        {
            Sw.SetProperty(Sw.FileProperties(doc), "Material", "\"SW-Material@" + file + "\"");
        }

        private static void CheckProperties(IModelDoc2 doc, string file)
        {
            ICustomPropertyManager properties = Sw.FileProperties(doc);
            foreach (string name in new[] { "Description", "PartNo", "Material" })
            {
                Log.Fact("file property " + Sw.DescribeProperty(properties, name));
            }
            string[] others = Sw.Items<string>(properties.GetNames()).Except(new[] { "Description", "PartNo", "Material" }).ToArray();
            if (others.Length > 0)
            {
                Log.Fact("other file properties (from the template): " + string.Join(", ", others));
            }
            ICustomPropertyManager configurationProperties = ((IModelDocExtension)doc.Extension).get_CustomPropertyManager(Configuration);
            string[] clash = Sw.Items<string>(configurationProperties.GetNames()).Intersect(new[] { "Description", "PartNo", "Material" }).ToArray();
            Sw.Require(clash.Length == 0, file + ": configuration properties also define " + string.Join(", ", clash) + ".");

            foreach (string sketch in new[] { Sketch1, Sketch2 })
            {
                IFeature feature = Sw.Feature(doc, sketch);
                if (feature != null)
                {
                    int status = ((ISketch)feature.GetSpecificFeature2()).GetConstrainedStatus();
                    Log.Fact(sketch + ": " + (swConstrainedStatus_e)status);
                }
                else
                {
                    Log.Fact(sketch + ": absent");
                }
            }
        }

        private static void RequireFullyDefined(IFeature sketchFeature)
        {
            int status = ((ISketch)sketchFeature.GetSpecificFeature2()).GetConstrainedStatus();
            Sw.Require(status == (int)swConstrainedStatus_e.swFullyConstrained,
                sketchFeature.Name + " is " + (swConstrainedStatus_e)status + ", expected fully defined.");
            Log.Fact(sketchFeature.Name + ": fully defined");
        }

        private static double X(object sketchPoint) => ((ISketchPoint)sketchPoint).X;

        private static double Y(object sketchPoint) => ((ISketchPoint)sketchPoint).Y;
    }
}
