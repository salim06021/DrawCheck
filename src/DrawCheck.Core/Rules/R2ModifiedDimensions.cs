using System.Collections.Generic;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core.Rules;

public sealed class R2ModifiedDimensions : IRule
{
	public string Id => "R2";

	public string Title => "Dimensions modified by hand";

	public IEnumerable<CheckItem> Run(DrawingContext drawing, DrawCheckConfig config)
	{
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_006c: Expected O, but got Unknown
		List<CheckItem> list = new List<CheckItem>();
		int num = 0;
		int num2 = 0;
		foreach (SheetInfo sheet in drawing.Sheets)
		{
			foreach (ViewInfo sheetAndView in sheet.SheetAndViews)
			{
				foreach (IDisplayDimension dimension in sheetAndView.Annotations.Dimensions)
				{
					num++;
					IAnnotation annotation = (IAnnotation)dimension.GetAnnotation();
					string detail;
					CheckStatus checkStatus = DimensionCheck.Evaluate(ReadFacts(dimension, annotation), out detail);
					if (checkStatus == CheckStatus.Ok)
					{
						num2++;
					}
					else
					{
						list.Add(new CheckItem(checkStatus, detail, sheet.Name, sheetAndView.IsSheet ? null : sheetAndView.Name, annotation));
					}
				}
			}
		}
		list.Add(new CheckItem(CheckStatus.Ok, num + ((num == 1) ? " dimension" : " dimensions") + " checked, " + num2 + " showing their model value."));
		return list;
	}

	private static DimensionFacts ReadFacts(IDisplayDimension dim, IAnnotation annotation)
	{
		DimensionFacts dimensionFacts = new DimensionFacts
		{
			Name = annotation.GetName(),
			IsHoleCallout = dim.IsHoleCallout(),
			IsOverridden = dim.GetOverride()
		};
		if (dimensionFacts.IsOverridden)
		{
			dimensionFacts.OverrideValue = dim.GetOverrideValue();
			dimensionFacts.DimensionType = dim.Type2;
		}
		if (!dimensionFacts.IsHoleCallout)
		{
			dimensionFacts.ShowsValue = dim.ShowDimensionValue;
			dimensionFacts.Text = dim.GetText(3) + " " + dim.GetText(1) + dim.GetText(2) + " " + dim.GetText(4);
		}
		return dimensionFacts;
	}
}
