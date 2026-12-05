using System.Collections.Generic;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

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
			List<string> unreadable = new List<string>();
			foreach (ViewInfo sheetAndView in sheet.SheetAndViews)
			{
				IReadOnlyList<IAnnotation> others;
				try
				{
					others = sheetAndView.OtherAnnotations;
				}
				catch (COMException)
				{
					// Said by R3 with the SOLIDWORKS error; here it only means a note may be missed.
					unreadable.Add(sheetAndView.IsSheet ? "the sheet itself" : "view " + sheetAndView.Name);
					continue;
				}
				foreach (IAnnotation otherAnnotation in others)
				{
					if (otherAnnotation.GetType() == (int)swAnnotationType_e.swNote && otherAnnotation.GetSpecificAnnotation() is INote note)
					{
						bool flag = otherAnnotation.OwnerType == (int)swAnnotationOwner_e.swAnnotationOwner_DrawingTemplate;
						string text = (flag ? "sheet format" : (sheetAndView.IsSheet ? "sheet" : ("view " + sheetAndView.Name)));
						list2.Add(new SheetNote(note.GetText(), flag, text));
					}
				}
			}
			string detail;
			CheckStatus status = ToleranceNoteCheck.Evaluate(list2, sheet.Sheet.SheetFormatVisible, config.ToleranceKeywords, unreadable, out detail);
			list.Add(new CheckItem(status, detail, sheet.Name));
		}
		return list;
	}
}
