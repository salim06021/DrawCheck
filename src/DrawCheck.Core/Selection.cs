using System;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core;

public static class Selection
{
	public static bool Show(ISldWorks app, DrawingContext drawing, CheckItem item, out string message)
	{
		if (item.TargetSheet == null && item.Annotation == null)
		{
			message = "Nothing to select for this line (it is not tied to a sheet or a view).";
			return false;
		}
		try
		{
			if (!(app.ActiveDoc is IModelDoc2 active) || !SameDocument(active, drawing))
			{
				message = "Make \"" + drawing.Title + "\" the active document in SOLIDWORKS, then double-click again.";
				return false;
			}
			if (item.TargetSheet != null && (!(drawing.Drawing.GetCurrentSheet() is ISheet sheet) || sheet.GetName() != item.TargetSheet) && !drawing.Drawing.ActivateSheet(item.TargetSheet))
			{
				message = "SOLIDWORKS could not activate sheet \"" + item.TargetSheet + "\".";
				return false;
			}
			if (item.Annotation != null)
			{
				if (!item.Annotation.Select3(Append: false, null))
				{
					message = "SOLIDWORKS did not select the item. Run the check again: the drawing may have changed.";
					return false;
				}
				message = "Selected in SOLIDWORKS.";
				return true;
			}
			if (item.View != null)
			{
				if (!drawing.Doc.Extension.SelectByID2(item.View, "DRAWINGVIEW", 0.0, 0.0, 0.0, Append: false, 0, null, 0))
				{
					message = "SOLIDWORKS did not select view \"" + item.View + "\". Run the check again: the drawing may have changed.";
					return false;
				}
				message = "View \"" + item.View + "\" selected in SOLIDWORKS.";
				return true;
			}
			message = "Sheet \"" + item.TargetSheet + "\" shown in SOLIDWORKS.";
			return true;
		}
		catch (Exception ex) when (ex is COMException || ex is InvalidComObjectException)
		{
			message = "SOLIDWORKS refused the selection (" + ex.Message + "). Run the check again.";
			return false;
		}
	}

	private static bool SameDocument(IModelDoc2 active, DrawingContext drawing)
	{
		string pathName = active.GetPathName();
		if (!string.IsNullOrEmpty(drawing.Path) || !string.IsNullOrEmpty(pathName))
		{
			return string.Equals(pathName, drawing.Path, StringComparison.OrdinalIgnoreCase);
		}
		return string.Equals(active.GetTitle(), drawing.Title, StringComparison.Ordinal);
	}
}
