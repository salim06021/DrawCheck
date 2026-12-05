using System;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DrawCheck.Core;

public sealed class ViewAnnotations
{
	public IReadOnlyList<IDisplayDimension> Dimensions { get; }

	public IReadOnlyList<IAnnotation> OtherAnnotations { get; }

	private ViewAnnotations(IList<IDisplayDimension> dimensions, IList<IAnnotation> others)
	{
		Dimensions = new List<IDisplayDimension>(dimensions).AsReadOnly();
		OtherAnnotations = new List<IAnnotation>(others).AsReadOnly();
	}

	internal static ViewAnnotations Read(IView view)
	{
		List<IDisplayDimension> list = new List<IDisplayDimension>();
		if (view.GetDisplayDimensions() is object[] array)
		{
			object[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				if (!(array2[i] is IDisplayDimension item))
				{
					throw new InvalidOperationException("IView.GetDisplayDimensions returned an object that is not a display dimension.");
				}
				list.Add(item);
			}
		}
		List<IAnnotation> list2 = new List<IAnnotation>();
		if (view.GetAnnotations() is object[] array3)
		{
			object[] array2 = array3;
			for (int i = 0; i < array2.Length; i++)
			{
				if (!(array2[i] is IAnnotation annotation))
				{
					throw new InvalidOperationException("IView.GetAnnotations returned an object that is not an annotation.");
				}
				if (annotation.GetType() != (int)swAnnotationType_e.swDisplayDimension)
				{
					list2.Add(annotation);
				}
			}
		}
		return new ViewAnnotations(list, list2);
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
