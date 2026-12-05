using System.Collections.Generic;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core;

public sealed class SheetInfo
{
	public ISheet Sheet { get; }

	public string Name { get; }

	public ViewInfo SheetView { get; }

	public IReadOnlyList<ViewInfo> Views { get; }

	public IEnumerable<ViewInfo> SheetAndViews
	{
		get
		{
			yield return SheetView;
			foreach (ViewInfo view in Views)
			{
				yield return view;
			}
		}
	}

	internal SheetInfo(ISheet sheet, string name, ViewInfo sheetView, IList<ViewInfo> views)
	{
		Sheet = sheet;
		Name = name;
		SheetView = sheetView;
		Views = new List<ViewInfo>(views).AsReadOnly();
	}
}
