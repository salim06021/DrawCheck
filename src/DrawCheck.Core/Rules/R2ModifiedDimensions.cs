using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DrawCheck.Core.Rules;

public sealed class R2ModifiedDimensions : IRule
{
	public string Id => "R2";

	public string Title => "Dimensions modified by hand";

	public IEnumerable<CheckItem> Run(DrawingContext drawing, DrawCheckConfig config)
	{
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
			dimensionFacts.Text = dim.GetText((int)swDimensionTextParts_e.swDimensionTextCalloutAbove) + " " + dim.GetText((int)swDimensionTextParts_e.swDimensionTextPrefix) + dim.GetText((int)swDimensionTextParts_e.swDimensionTextSuffix) + " " + dim.GetText((int)swDimensionTextParts_e.swDimensionTextCalloutBelow);
		}
		return dimensionFacts;
	}
}
