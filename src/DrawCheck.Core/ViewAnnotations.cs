using System;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DrawCheck.Core;

// The two lists are read apart (1.1.1 read both at once): on a drawing opened hidden (folder mode),
// SOLIDWORKS 2026 fails IView.GetAnnotations (RPC_E_SERVERFAULT) on any view holding a geometric tolerance,
// while IView.GetDisplayDimensions still works. Reading apart keeps R2 (dimensions only) checkable.
public static class ViewAnnotations
{
	internal static IReadOnlyList<IDisplayDimension> ReadDimensions(IView view)
	{
		List<IDisplayDimension> dimensions = new List<IDisplayDimension>();
		if (view.GetDisplayDimensions() is object[] objects)
		{
			foreach (object item in objects)
			{
				if (!(item is IDisplayDimension dimension))
				{
					throw new InvalidOperationException("IView.GetDisplayDimensions returned an object that is not a display dimension.");
				}
				dimensions.Add(dimension);
			}
		}
		return dimensions.AsReadOnly();
	}

	/// <summary>The annotations of the view other than dimensions.</summary>
	internal static IReadOnlyList<IAnnotation> ReadOthers(IView view)
	{
		List<IAnnotation> others = new List<IAnnotation>();
		if (view.GetAnnotations() is object[] objects)
		{
			foreach (object item in objects)
			{
				if (!(item is IAnnotation annotation))
				{
					throw new InvalidOperationException("IView.GetAnnotations returned an object that is not an annotation.");
				}
				if (annotation.GetType() != (int)swAnnotationType_e.swDisplayDimension)
				{
					others.Add(annotation);
				}
			}
		}
		return others.AsReadOnly();
	}

	/// <summary>Text of an unverifiable item for a view whose annotations other than dimensions could not be read.</summary>
	public static string UnreadableText(string what, Exception ex)
	{
		return "The annotations other than dimensions of " + what + " could not be read, so they were not checked: " + CheckEngine.Describe(ex)
			+ ". SOLIDWORKS can fail to read geometric tolerances when the drawing is opened hidden (folder mode): open the drawing and use \"Check active drawing\".";
	}

	public static string TypeName(int annotationType)
	{
		return (swAnnotationType_e)annotationType switch
		{
			swAnnotationType_e.swDisplayDimension => "Dimension", 
			swAnnotationType_e.swNote => "Note", 
			swAnnotationType_e.swGTol => "Geometric tolerance", 
			swAnnotationType_e.swSFSymbol => "Surface finish symbol", 
			swAnnotationType_e.swDatumTag => "Datum feature symbol", 
			swAnnotationType_e.swDatumTargetSym => "Datum target", 
			swAnnotationType_e.swWeldSymbol => "Weld symbol", 
			swAnnotationType_e.swWeldBeadSymbol => "Weld bead", 
			swAnnotationType_e.swCenterMarkSym => "Center mark", 
			swAnnotationType_e.swCenterLine => "Centerline", 
			swAnnotationType_e.swCThread => "Cosmetic thread", 
			swAnnotationType_e.swDowelSym => "Dowel pin symbol", 
			swAnnotationType_e.swBlock => "Block", 
			swAnnotationType_e.swTableAnnotation => "Table", 
			swAnnotationType_e.swLeader => "Leader", 
			swAnnotationType_e.swCustomSymbol => "Custom symbol", 
			swAnnotationType_e.swDatumOrigin => "Datum origin", 
			swAnnotationType_e.swRevisionCloud => "Revision cloud", 
			_ => "Annotation (type " + annotationType + ")", 
		};
	}
}
