using System;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace BoltDemo
{
    /// <summary>
    /// Bolt fixed at the origin; nut coaxial, wings along X, its bearing face 17.25 below the bolt's. Two configurations:
    /// "Detaillee" (both parts with modelled threads, screwed: almost no interference thanks to the 6H/6g allowance) and
    /// "Simplifiee" (cosmetic threads, for the drawing, ISO 6410). Also a close-up image of the thread engagement.
    /// </summary>
    internal sealed class BoltAssembly
    {
        private readonly ISldWorks _app;
        private readonly Design _design;

        public BoltAssembly(ISldWorks app, Design design)
        {
            _app = app;
            _design = design;
        }

        public void Build()
        {
            Log.Step("Assembly " + Design.Assembly);
            IModelDoc2 boltDoc = Open(Design.Bolt);
            IModelDoc2 nutDoc = Open(Design.Nut);
            IModelDoc2 doc = Sw.NewDocument(_app, swUserPreferenceStringValue_e.swDefaultTemplateAssembly, "assembly");
            IAssemblyDoc assembly = (IAssemblyDoc)doc;
            ((IConfiguration)doc.GetActiveConfiguration()).Name = ModelledThread.Detailed;

            IComponent2 bolt = assembly.AddComponent5(_design.PathOf(Design.Bolt), (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig,
                "", false, "", 0, 0, 0);
            Sw.Require(bolt != null, "The bolt was not added to the assembly.");
            // AddComponent5 puts the centre of the bounding box on the point: bring the bolt origin onto the assembly origin.
            IMathUtility math = (IMathUtility)_app.GetMathUtility();
            bolt.Transform2 = (MathTransform)math.CreateTransform(new double[] { 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0 });
            doc.EditRebuild3();
            double[] b = (double[])bolt.Transform2.ArrayData;
            Sw.Require(Sw.Near(b[9], 0) && Sw.Near(b[10], 0) && Sw.Near(b[11], 0) && Sw.Near(b[0], 1) && Sw.Near(b[4], 1),
                "The bolt is not at the assembly origin.");
            doc.ClearSelection2(true);
            Sw.Require(bolt.Select4(false, null, false), "Could not select the bolt component.");
            assembly.FixComponent();
            doc.ClearSelection2(true);

            IComponent2 nut = assembly.AddComponent5(_design.PathOf(Design.Nut), (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig,
                "", false, "", 0, -Design.NutOffset * Sw.Mm - 0.005, 0);
            Sw.Require(nut != null, "The nut was not added to the assembly.");
            UseConfiguration(doc, ModelledThread.Detailed, bolt, nut);
            Log.Info("components: " + bolt.Name2 + " (fixed), " + nut.Name2);

            // Coaxial with the wings along X: the Front (XY) and Right (YZ) planes of both parts coincide, aligned.
            // (The modelled tapping leaves no cylindrical bore face for a concentric mate.)
            IFeature[] boltPlanes = Sw.DefaultPlanes(boltDoc);
            IFeature[] nutPlanes = Sw.DefaultPlanes(nutDoc);
            int error = 0;
            foreach (int i in new[] { 0, 2 })
            {
                SelectFeatures(doc, bolt, boltPlanes[i].Name, nut, nutPlanes[i].Name);
                IMate2 mate = assembly.AddMate5((int)swMateType_e.swMateCOINCIDENT, (int)swMateAlign_e.swMateAlignALIGNED, false,
                    0, 0, 0, 0, 0, 0, 0, 0, false, false, 0, out error);
                Sw.Require(mate != null, "The coincident mate of " + boltPlanes[i].Name + " failed (error " + error + ").");
            }

            // Bearing faces 17.25 apart, facing each other (planar in both configurations).
            IFace2 boltBearing = Sw.PlanarFaces(Sw.SolidBody((IPartDoc)boltDoc), -1, 0).Single();
            IFace2 nutBearing = Sw.PlanarFaces(Sw.SolidBody((IPartDoc)nutDoc), 1, 0).Single();
            double distance = Design.NutOffset * Sw.Mm;
            foreach (bool flip in new[] { false, true })
            {
                SelectFaces(doc, bolt, boltBearing, nut, nutBearing);
                IMate2 mate = assembly.AddMate5((int)swMateType_e.swMateDISTANCE, (int)swMateAlign_e.swMateAlignCLOSEST, flip,
                    distance, distance, distance, 0, 0, 0, 0, 0, false, false, 0, out error);
                Sw.Require(mate != null, "The distance mate failed (error " + error + ").");
                doc.EditRebuild3();
                double[] t = (double[])nut.Transform2.ArrayData;
                if (Sw.Near(t[10], -distance, 1e-7))
                {
                    break;
                }
                Sw.Require(!flip, "The nut is at y " + Sw.M(t[10]) + " after flipping the distance mate.");
                Log.Info("distance mate on the wrong side (nut at y " + Sw.M(t[10]) + "): flipped");
                doc.ClearSelection2(true);
                ((IFeature)mate).Select2(false, 0);
                doc.Extension.DeleteSelection2(0);
            }
            doc.ClearSelection2(true);
            doc.EditRebuild3();

            double[] m = (double[])nut.Transform2.ArrayData;
            Log.Fact("nut position (mm): " + Sw.M(m[9]) + ", " + Sw.M(m[10]) + ", " + Sw.M(m[11]) + "; rotation diagonal: "
                + Sw.F(m[0]) + " " + Sw.F(m[4]) + " " + Sw.F(m[8]));
            Sw.Require(Sw.Near(m[9], 0, 1e-7) && Sw.Near(m[10], -distance, 1e-7) && Sw.Near(m[11], 0, 1e-7)
                && Sw.Near(m[0], 1, 1e-9) && Sw.Near(m[4], 1, 1e-9) && Sw.Near(m[8], 1, 1e-9),
                "The nut is not coaxial, 17.25 below the bolt bearing face, with its wings along X.");

            // Detailed: the modelled threads mesh, with the 6H/6g allowance only.
            double detailed = Interferences(assembly, ModelledThread.Detailed);
            Sw.Require(detailed < 0.5, "The modelled threads interfere (" + Sw.F(detailed, "0.000") + " mm3): they do not mesh.");

            Sw.SaveAs(doc, _design.PathOf(Design.Assembly));   // configurations are added to the saved document
            if (ModelledThread.HasSimplified(boltDoc) && ModelledThread.HasSimplified(nutDoc))
            {
                try
                {
                    Simplified(doc, assembly, bolt.Name2, nut.Name2);
                }
                catch (DemoException ex)
                {
                    Log.Warn(ex.Message + " The assembly configuration " + ModelledThread.Simplified + " is deleted, the assembly keeps "
                        + ModelledThread.Detailed + " only");
                    ModelledThread.Activate(doc, ModelledThread.Detailed);
                    Sw.Require(doc.DeleteConfiguration2(ModelledThread.Simplified), "Could not delete " + ModelledThread.Simplified + ".");
                }
            }
            else
            {
                Log.Warn("the parts have no " + ModelledThread.Simplified + " configuration: the assembly has " + ModelledThread.Detailed + " only");
            }

            ModelledThread.Activate(doc, ModelledThread.Detailed);
            doc.EditRebuild3();
            Sw.Require(bolt.ReferencedConfiguration == ModelledThread.Detailed && nut.ReferencedConfiguration == ModelledThread.Detailed,
                "The components of " + ModelledThread.Detailed + " do not use their detailed configuration.");

            Sw.Save(doc);
            Sw.SetProperty(doc, "Description", "Ensemble vis + écrou");
            Sw.SetProperty(doc, "PartNo", "VM10-EP-000");
            Sw.SetProperty(doc, "Material", "Voir nomenclature");
            Sw.SetProperty(doc, "Finish", "Zingué Fe/Zn 8 (ISO 4042), sans Cr VI");
            Sw.SetProperty(doc, "Weight", "\"SW-Mass@@" + ModelledThread.Detailed + "@" + Design.Assembly + "\"");
            doc.EditRebuild3();
            Log.Fact("mass " + Sw.Resolved(doc, "Weight") + " (" + ModelledThread.Detailed + ")");
            Sw.Save(doc);

            CloseUp(doc, bolt, nut);
            Sw.Close(_app, doc);   // the section of the close-up is not saved
            Sw.Close(_app, boltDoc);
            Sw.Close(_app, nutDoc);
        }

        /// <summary>The "Simplifiee" assembly configuration: both parts with their cosmetic threads.</summary>
        private static void Simplified(IModelDoc2 doc, IAssemblyDoc assembly, string bolt, string nut)
        {
            Sw.Require(doc.ConfigurationManager.AddConfiguration2(ModelledThread.Simplified, "", "", 0, "", "Représentation simplifiée ISO 6410", true) != null,
                "The assembly configuration " + ModelledThread.Simplified + " was not created.");
            ModelledThread.Activate(doc, ModelledThread.Simplified);
            // Components taken again in this configuration: those of Detaillee did not switch (as the part features).
            UseConfiguration(doc, ModelledThread.Simplified, Component(assembly, bolt), Component(assembly, nut));
            // Simplified: the bolt shank, modelled at d = 10, against the nut bore, modelled at D1 = 8.376, over the hub.
            double simplified = Interferences(assembly, ModelledThread.Simplified);
            double expected = Math.PI * (Math.Pow(Design.D / 2, 2) - Math.Pow(Design.InternalMinor / 2, 2)) * Design.HubHeight;
            Sw.Require(Math.Abs(simplified - expected) < 0.5, "In " + ModelledThread.Simplified + " only the shank against the bore ("
                + Sw.F(expected, "0.00") + " mm3) was expected.");
        }

        private static IComponent2 Component(IAssemblyDoc assembly, string name)
        {
            IComponent2 component = assembly.GetComponentByName(name);
            Sw.Require(component != null, "No component " + name + ".");
            return component;
        }

        private IModelDoc2 Open(string file)
        {
            int errors = 0;
            int warnings = 0;
            IModelDoc2 doc = _app.OpenDoc6(_design.PathOf(file), (int)swDocumentTypes_e.swDocPART, (int)swOpenDocOptions_e.swOpenDocOptions_Silent,
                "", ref errors, ref warnings);
            Sw.Require(doc != null, "Could not open " + file + " (errors " + errors + ").");
            return doc;
        }

        /// <summary>The components use this configuration of their part in the active assembly configuration.</summary>
        private static void UseConfiguration(IModelDoc2 doc, string configuration, params IComponent2[] components)
        {
            Sw.Require(((IConfiguration)doc.GetActiveConfiguration()).Name == configuration, configuration + " is not the active assembly configuration.");
            foreach (IComponent2 component in components)
            {
                component.ReferencedConfiguration = configuration;
            }
            doc.EditRebuild3();
            foreach (IComponent2 component in components)
            {
                Sw.Require(component.ReferencedConfiguration == configuration, component.Name2 + " does not use " + configuration + ".");
            }
            Log.Fact("assembly configuration " + configuration + ": " + string.Join(", ", components.Select(c => c.Name2 + " -> " + c.ReferencedConfiguration)));
        }

        /// <summary>Selects a feature (a plane) of each component, with mark 1 (mate entities).</summary>
        private static void SelectFeatures(IModelDoc2 doc, IComponent2 c1, string f1, IComponent2 c2, string f2)
        {
            doc.ClearSelection2(true);
            IFeature a = c1.FeatureByName(f1);
            IFeature b = c2.FeatureByName(f2);
            Sw.Require(a != null && b != null, "No plane " + f1 + " / " + f2 + " in the components.");
            Sw.Require(a.Select2(false, 1) && b.Select2(true, 1), "Could not select the planes " + f1 + " and " + f2 + ".");
        }

        /// <summary>Selects a face of each component, in the assembly, with mark 1 (mate entities).</summary>
        private static void SelectFaces(IModelDoc2 doc, IComponent2 c1, IFace2 f1, IComponent2 c2, IFace2 f2)
        {
            ISelectionMgr selection = (ISelectionMgr)doc.SelectionManager;
            ISelectData data = (ISelectData)selection.CreateSelectData();
            data.Mark = 1;
            doc.ClearSelection2(true);
            IEntity e1 = (IEntity)c1.GetCorrespondingEntity(f1);
            IEntity e2 = (IEntity)c2.GetCorrespondingEntity(f2);
            Sw.Require(e1 != null && e2 != null, "No assembly face for the mate.");
            Sw.Require(e1.Select4(false, (SelectData)data) && e2.Select4(true, (SelectData)data), "Could not select the mate faces.");
        }

        /// <summary>Total interference volume (mm3) of the active configuration.</summary>
        private static double Interferences(IAssemblyDoc assembly, string configuration)
        {
            IInterferenceDetectionMgr manager = assembly.InterferenceDetectionManager;
            manager.TreatCoincidenceAsInterference = false;
            manager.TreatSubAssembliesAsComponents = true;
            manager.IncludeMultibodyPartInterferences = false;
            manager.IgnoreHiddenBodies = true;
            IInterference[] found = Sw.Items<IInterference>(manager.GetInterferences());
            double total = found.Sum(i => i.Volume) * 1e9;
            manager.Done();
            Log.Fact("interferences in " + configuration + ": " + found.Length + ", " + Sw.F(total, "0.000") + " mm3");
            return total;
        }

        /// <summary>Close-up of the modelled thread in the nut: section by the Front plane, front view, shaded with edges,
        /// zoomed on the hub, saved as PNG next to the other files.</summary>
        private void CloseUp(IModelDoc2 doc, IComponent2 bolt, IComponent2 nut)
        {
            IModelViewManager views = doc.ModelViewManager;
            ISectionViewData data = views.CreateSectionViewData();
            data.FirstPlane = Sw.DefaultPlanes(doc)[0];
            data.FirstOffset = 0;
            data.ShowSectionCap = true;
            data.GraphicsOnlySection = true;
            Sw.Require(views.CreateSectionView((SectionViewData)data), "The section of the close-up failed.");
            doc.ShowNamedView2("", (int)swStandardViews_e.swFrontView);
            doc.ViewDisplayShaded();
            ((IModelView)doc.ActiveView).DisplayMode = (int)swViewDisplayMode_e.swViewDisplayMode_ShadedWithEdges;
            // One colour per part, for this image only (the assembly is closed without saving):
            // [R, G, B, ambient, diffuse, specular, shininess, transparency, emission].
            bolt.SetMaterialPropertyValues2(new[] { 0.45, 0.55, 0.70, 0.5, 0.8, 0.3, 0.3, 0.0, 0.0 }, (int)swInConfigurationOpts_e.swThisConfiguration, null);
            nut.SetMaterialPropertyValues2(new[] { 0.85, 0.62, 0.20, 0.5, 0.8, 0.3, 0.3, 0.0, 0.0 }, (int)swInConfigurationOpts_e.swThisConfiguration, null);
            double top = -Design.NutOffset + 2;
            double bottom = -Design.NutOffset - Design.HubHeight - 2;
            doc.ViewZoomTo2(-7 * Sw.Mm, bottom * Sw.Mm, 0, 7 * Sw.Mm, top * Sw.Mm, 0);
            doc.GraphicsRedraw2();
            string path = _design.PathOf(Design.CloseUp);
            int errors = 0;
            int warnings = 0;
            bool saved = doc.Extension.SaveAs3(path, (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                (int)(swSaveAsOptions_e.swSaveAsOptions_Silent | swSaveAsOptions_e.swSaveAsOptions_Copy), null, null, ref errors, ref warnings);
            Sw.Require(saved && System.IO.File.Exists(path), "The close-up image was not saved (errors " + errors + ").");
            Log.Fact("close-up " + Design.CloseUp + ", " + new System.IO.FileInfo(path).Length / 1024 + " KB");
        }
    }
}
