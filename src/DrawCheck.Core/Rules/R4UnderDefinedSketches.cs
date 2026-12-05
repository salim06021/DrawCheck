using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;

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
				case 2:
					list.Add(new CheckItem(CheckStatus.Unverifiable, "Assembly " + modelLabel + ": the parts inside an assembly are not checked by this version.", sheet.Name, view.Name));
					continue;
				case 1:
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
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Expected O, but got Unknown
		List<CheckItem> list = new List<CheckItem>();
		if (!(((IFeatureManager)part.FeatureManager).GetFeatures(false) is object[] array))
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
			IFeature val = (IFeature)array2[i];
			string typeName = val.GetTypeName2();
			if ((typeName != "ProfileFeature" && typeName != "3DProfileFeature") || !hashSet.Add(val.Name))
			{
				continue;
			}
			IFeature ownerFeature = (IFeature)(object)val.GetOwnerFeature();
			if (ownerFeature != null && SketchCheck.IsAutomaticFlatPatternSketch(ownerFeature.GetTypeName2()))
			{
				list2.Add(val.Name);
				continue;
			}
			num++;
			object specificFeature = val.GetSpecificFeature2();
			ISketch val2 = (ISketch)((specificFeature is ISketch) ? specificFeature : null);
			if (val2 == null)
			{
				list.Add(new CheckItem(CheckStatus.Unverifiable, "Part " + title + ", sketch \"" + val.Name + "\": the sketch could not be read.", sheet, view));
				continue;
			}
			string state;
			CheckStatus checkStatus = SketchCheck.Evaluate(val2.GetConstrainedStatus(), out state);
			if (checkStatus == CheckStatus.Ok)
			{
				num2++;
				continue;
			}
			list.Add(new CheckItem(checkStatus, "Part " + title + ", sketch \"" + val.Name + "\": " + state + ".", sheet, view));
		}
		list.Add(new CheckItem(CheckStatus.Ok, "Part " + title + ": " + num + ((num == 1) ? " sketch" : " sketches") + " checked, " + num2 + " fully defined" + ((list2.Count > 0) ? ("; not counted: automatic flat-pattern sketches " + string.Join(", ", list2.Select((string n) => "\"" + n + "\""))) : string.Empty) + ".", sheet, view));
		return list;
	}
}
