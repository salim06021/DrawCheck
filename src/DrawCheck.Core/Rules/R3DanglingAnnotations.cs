using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DrawCheck.Core.Rules;

public sealed class R3DanglingAnnotations : IRule
{
	public string Id => "R3";

	public string Title => "Dangling annotations";

	public IEnumerable<CheckItem> Run(DrawingContext drawing, DrawCheckConfig config)
	{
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
					IAnnotation annotation = (IAnnotation)dimension.GetAnnotation();
					if (annotation.IsDangling())
					{
						list.Add(new CheckItem(CheckStatus.Error, DimensionCheck.Label(annotation.GetName()) + " is dangling.", sheet.Name, view, annotation));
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
		if (type == (int)swAnnotationType_e.swNote)
		{
			string text2 = TextMatch.OneLine((annotation.GetSpecificAnnotation() is INote note) ? note.GetText() : null, 60);
			if (text2.Length > 0)
			{
				text = text + " \"" + text2 + "\"";
			}
		}
		return text;
	}
}
