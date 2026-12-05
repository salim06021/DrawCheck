using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DrawCheck.Core.Rules;

public sealed class R4UnderDefinedSketches : IRule
{
	public string Id => "R4";

	public string Title => "Sketches not fully defined in referenced parts";

	public IEnumerable<CheckItem> Run(DrawingContext drawing, DrawCheckConfig config)
	{
		List<CheckItem> list = new List<CheckItem>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (SheetInfo sheet in drawing.Sheets)
		{
			foreach (ViewInfo view in sheet.Views)
			{
				if (!view.HasModel || !hashSet.Add(view.ModelName))
				{
					continue;
				}
				if (view.Model == null)
				{
					list.Add(new CheckItem(CheckStatus.Unverifiable, view.ModelProblem ?? ("Model \"" + view.ModelName + "\" is not loaded in SOLIDWORKS."), sheet.Name, view.Name));
					continue;
				}
				int type = view.Model.GetType();
				string modelLabel = view.ModelLabel;
				switch (type)
				{
				case (int)swDocumentTypes_e.swDocASSEMBLY:
					list.Add(new CheckItem(CheckStatus.Unverifiable, "Assembly " + modelLabel + ": the parts inside an assembly are not checked by this version.", sheet.Name, view.Name));
					continue;
				case (int)swDocumentTypes_e.swDocPART:
					list.AddRange(CheckPart(view.Model, modelLabel, sheet.Name, view.Name));
					continue;
				}
				list.Add(new CheckItem(CheckStatus.Unverifiable, "Model " + modelLabel + " is not a part (document type " + type + ").", sheet.Name, view.Name));
			}
		}
		if (hashSet.Count == 0)
		{
			list.Add(new CheckItem(CheckStatus.Unverifiable, "No drawing view shows a model."));
		}
		return list;
	}

	private static IEnumerable<CheckItem> CheckPart(IModelDoc2 part, string title, string sheet, string view)
	{
		List<CheckItem> list = new List<CheckItem>();
		if (!(part.FeatureManager.GetFeatures(ToplevelOnly: false) is object[] array))
		{
			list.Add(new CheckItem(CheckStatus.Unverifiable, "Part " + title + ": IFeatureManager.GetFeatures returned nothing.", sheet, view));
			return list;
		}
		int num = 0;
		int num2 = 0;
		List<string> list2 = new List<string>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		object[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			IFeature feature = (IFeature)array2[i];
			string typeName = feature.GetTypeName2();
			if ((typeName != "ProfileFeature" && typeName != "3DProfileFeature") || !hashSet.Add(feature.Name))
			{
				continue;
			}
			IFeature ownerFeature = feature.GetOwnerFeature();
			if (ownerFeature != null && SketchCheck.IsAutomaticFlatPatternSketch(ownerFeature.GetTypeName2()))
			{
				list2.Add(feature.Name);
				continue;
			}
			num++;
			if (!(feature.GetSpecificFeature2() is ISketch sketch))
			{
				list.Add(new CheckItem(CheckStatus.Unverifiable, "Part " + title + ", sketch \"" + feature.Name + "\": the sketch could not be read.", sheet, view));
				continue;
			}
			string state;
			CheckStatus checkStatus = SketchCheck.Evaluate(sketch.GetConstrainedStatus(), out state);
			if (checkStatus == CheckStatus.Ok)
			{
				num2++;
				continue;
			}
			list.Add(new CheckItem(checkStatus, "Part " + title + ", sketch \"" + feature.Name + "\": " + state + ".", sheet, view));
		}
		list.Add(new CheckItem(CheckStatus.Ok, "Part " + title + ": " + num + ((num == 1) ? " sketch" : " sketches") + " checked, " + num2 + " fully defined" + ((list2.Count > 0) ? ("; not counted: automatic flat-pattern sketches " + string.Join(", ", list2.Select((string n) => "\"" + n + "\""))) : string.Empty) + ".", sheet, view));
		return list;
	}
}
