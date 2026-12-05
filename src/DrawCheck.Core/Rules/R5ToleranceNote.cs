using System.Collections.Generic;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core.Rules;

public sealed class R5ToleranceNote : IRule
{
	public string Id => "R5";

	public string Title => "General tolerance note";

	public IEnumerable<CheckItem> Run(DrawingContext drawing, DrawCheckConfig config)
	{
		List<CheckItem> list = new List<CheckItem>();
		foreach (SheetInfo sheet in drawing.Sheets)
		{
			List<SheetNote> list2 = new List<SheetNote>();
			foreach (ViewInfo sheetAndView in sheet.SheetAndViews)
			{
				foreach (IAnnotation otherAnnotation in sheetAndView.Annotations.OtherAnnotations)
				{
					if (otherAnnotation.GetType() == 6)
					{
						object specificAnnotation = otherAnnotation.GetSpecificAnnotation();
						INote val = (INote)((specificAnnotation is INote) ? specificAnnotation : null);
						if (val != null)
						{
							bool flag = otherAnnotation.OwnerType == 2;
							string text = (flag ? "sheet format" : (sheetAndView.IsSheet ? "sheet" : ("view " + sheetAndView.Name)));
							list2.Add(new SheetNote(val.GetText(), flag, text));
						}
					}
				}
			}
			string detail;
			CheckStatus status = ToleranceNoteCheck.Evaluate(list2, sheet.Sheet.SheetFormatVisible, config.ToleranceKeywords, out detail);
			list.Add(new CheckItem(status, detail, sheet.Name));
		}
		return list;
	}
}
