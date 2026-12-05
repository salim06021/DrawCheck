using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core.Rules;

public sealed class R1TitleBlockProperties : IRule
{
	public string Id => "R1";

	public string Title => "Title block / mandatory properties";

	public IEnumerable<CheckItem> Run(DrawingContext drawing, DrawCheckConfig config)
	{
		List<CheckItem> list = new List<CheckItem>();
		IReadOnlyList<RequiredProperty> requiredProperties = config.RequiredProperties;
		List<RequiredProperty> list2 = requiredProperties.Where((RequiredProperty p) => p.Source != PropertySource.Model).ToList();
		List<RequiredProperty> list3 = requiredProperties.Where((RequiredProperty p) => p.Source != PropertySource.Drawing).ToList();
		if (list2.Count > 0)
		{
			ICustomPropertyManager manager = (ICustomPropertyManager)(object)((IModelDocExtension)drawing.Doc.Extension)[""];
			foreach (RequiredProperty item in list2)
			{
				string detail;
				CheckStatus status = PropertyCheck.Evaluate(Read(manager, item.Name), out detail);
				list.Add(new CheckItem(status, item.Name + " (drawing) " + detail));
			}
		}
		if (list3.Count > 0)
		{
			list.AddRange(CheckModels(drawing, list3));
		}
		return list;
	}

	private static IEnumerable<CheckItem> CheckModels(DrawingContext drawing, IList<RequiredProperty> props)
	{
		List<CheckItem> list = new List<CheckItem>();
		List<KeyValuePair<ViewInfo, List<string>>> list2 = new List<KeyValuePair<ViewInfo, List<string>>>();
		foreach (SheetInfo sheet2 in drawing.Sheets)
		{
			string reason;
			ViewInfo target = TitleBlockView(sheet2, out reason);
			if (target == null)
			{
				list.Add(new CheckItem(CheckStatus.Unverifiable, "Model properties: " + reason, sheet2.Name));
			}
			else if (target.Model == null)
			{
				list.Add(new CheckItem(CheckStatus.Unverifiable, "Model properties: " + (target.ModelProblem ?? ("model \"" + target.ModelName + "\" is not loaded in SOLIDWORKS.")), sheet2.Name, target.Name));
			}
			else if (target.Configuration.Length == 0)
			{
				list.Add(new CheckItem(CheckStatus.Unverifiable, "Model properties: the drawing does not say which configuration of " + target.ModelLabel + ", view \"" + target.Name + "\", shows (detailing mode?), and the model has more than one.", sheet2.Name, target.Name));
			}
			else
			{
				KeyValuePair<ViewInfo, List<string>> keyValuePair = list2.FirstOrDefault((KeyValuePair<ViewInfo, List<string>> t) => SameModel(t.Key, target));
				if (keyValuePair.Key != null)
				{
					keyValuePair.Value.Add(sheet2.Name);
					continue;
				}
				list2.Add(new KeyValuePair<ViewInfo, List<string>>(target, new List<string> { sheet2.Name }));
			}
		}
		foreach (KeyValuePair<ViewInfo, List<string>> item in list2)
		{
			ViewInfo key = item.Key;
			string sheet = string.Join(", ", item.Value);
			string modelLabel = key.ModelLabel;
			ICustomPropertyManager manager = (ICustomPropertyManager)(object)((IModelDocExtension)key.Model.Extension)[""];
			ICustomPropertyManager manager2 = (ICustomPropertyManager)(object)((IModelDocExtension)key.Model.Extension)[key.Configuration];
			foreach (RequiredProperty prop in props)
			{
				PropertyRead fileLevel = Read(manager, prop.Name);
				PropertyRead configLevel = Read(manager2, prop.Name);
				string detail;
				CheckStatus status = PropertyCheck.EvaluateModel(fileLevel, configLevel, key.Configuration, out detail);
				list.Add(new CheckItem(status, prop.Name + " (model " + modelLabel + ") " + detail, sheet, key.Name, null, item.Value[0]));
			}
		}
		return list;
	}

	private static ViewInfo TitleBlockView(SheetInfo sheet, out string reason)
	{
		List<ViewInfo> list = sheet.Views.Where((ViewInfo viewInfo2) => viewInfo2.HasModel).ToList();
		if (list.Count == 0)
		{
			reason = "the sheet has no view showing a model.";
			return null;
		}
		List<ViewInfo> list2 = new List<ViewInfo>();
		foreach (ViewInfo v in list)
		{
			if (!list2.Any((ViewInfo d) => SameModel(d, v)))
			{
				list2.Add(v);
			}
		}
		if (list2.Count == 1)
		{
			reason = null;
			return list2[0];
		}
		string named = sheet.Sheet.CustomPropertyView ?? string.Empty;
		ViewInfo viewInfo = list.FirstOrDefault((ViewInfo viewInfo2) => string.Equals(viewInfo2.Name, named, StringComparison.Ordinal));
		if (viewInfo != null)
		{
			reason = null;
			return viewInfo;
		}
		reason = "the sheet shows " + list2.Count + " different models or configurations, and the sheet properties name no view of this sheet (\"" + named + "\"), so the title block model is unknown.";
		return null;
	}

	private static bool SameModel(ViewInfo a, ViewInfo b)
	{
		if (string.Equals(a.ModelName, b.ModelName, StringComparison.OrdinalIgnoreCase))
		{
			return string.Equals(a.Configuration, b.Configuration, StringComparison.Ordinal);
		}
		return false;
	}

	private static PropertyRead Read(ICustomPropertyManager manager, string name)
	{
		if (manager == null)
		{
			return PropertyRead.Failed("no custom property manager.");
		}
		string valOut = default(string);
		string resolvedValOut = default(string);
		bool wasResolved = default(bool);
		bool flag = default(bool);
		return PropertyRead.FromGet6(manager.Get6(name, true, ref valOut, ref resolvedValOut, ref wasResolved, ref flag), valOut, resolvedValOut, wasResolved);
	}
}
