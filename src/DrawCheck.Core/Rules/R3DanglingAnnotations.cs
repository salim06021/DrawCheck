using System.Collections.Generic;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core.Rules;

public sealed class R3DanglingAnnotations : IRule
{
	public string Id => "R3";

	public string Title => "Dangling annotations";

	public IEnumerable<CheckItem> Run(DrawingContext drawing, DrawCheckConfig config)
	{
		//IL_0077: Unknown result type (might be due to invalid IL or missing references)
		//IL_007e: Expected O, but got Unknown
		List<CheckItem> list = new List<CheckItem>();
		int num = 0;
		foreach (SheetInfo sheet in drawing.Sheets)
		{
			foreach (ViewInfo sheetAndView in sheet.SheetAndViews)
			{
				string view = (sheetAndView.IsSheet ? null : sheetAndView.Name);
				foreach (IDisplayDimension dimension in sheetAndView.Annotations.Dimensions)
				{
					num++;
					IAnnotation val = (IAnnotation)dimension.GetAnnotation();
					if (val.IsDangling())
					{
						list.Add(new CheckItem(CheckStatus.Error, DimensionCheck.Label(val.GetName()) + " is dangling.", sheet.Name, view, val));
					}
				}
				foreach (IAnnotation otherAnnotation in sheetAndView.Annotations.OtherAnnotations)
				{
					num++;
					if (otherAnnotation.IsDangling())
					{
						list.Add(new CheckItem(CheckStatus.Error, Describe(otherAnnotation) + " is dangling.", sheet.Name, view, otherAnnotation));
					}
				}
			}
		}
		int count = list.Count;
		list.Add(new CheckItem(CheckStatus.Ok, num + ((num == 1) ? " annotation" : " annotations") + " checked (dimensions included), " + (num - count) + " attached."));
		return list;
	}

	private static string Describe(IAnnotation annotation)
	{
		int type = annotation.GetType();
		string text = ViewAnnotations.TypeName(type) + " " + annotation.GetName();
		if (type == 6)
		{
			object specificAnnotation = annotation.GetSpecificAnnotation();
			INote val = (INote)((specificAnnotation is INote) ? specificAnnotation : null);
			string text2 = TextMatch.OneLine((val != null) ? val.GetText() : null, 60);
			if (text2.Length > 0)
			{
				text = text + " \"" + text2 + "\"";
			}
		}
		return text;
	}
}
