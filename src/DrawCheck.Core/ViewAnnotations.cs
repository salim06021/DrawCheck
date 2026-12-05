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
			foreach (object obj in array2)
			{
				IDisplayDimension val = (IDisplayDimension)((obj is IDisplayDimension) ? obj : null);
				if (val == null)
				{
					throw new InvalidOperationException("IView.GetDisplayDimensions returned an object that is not a display dimension.");
				}
				list.Add(val);
			}
		}
		List<IAnnotation> list2 = new List<IAnnotation>();
		if (view.GetAnnotations() is object[] array3)
		{
			object[] array2 = array3;
			foreach (object obj2 in array2)
			{
				IAnnotation val2 = (IAnnotation)((obj2 is IAnnotation) ? obj2 : null);
				if (val2 == null)
				{
					throw new InvalidOperationException("IView.GetAnnotations returned an object that is not an annotation.");
				}
				if (val2.GetType() != 4)
				{
					list2.Add(val2);
				}
			}
		}
		return new ViewAnnotations(list, list2);
	}

	public static string TypeName(int annotationType)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0004: Unknown result type (might be due to invalid IL or missing references)
		//IL_0052: Expected I4, but got Unknown
		swAnnotationType_e val = (swAnnotationType_e)annotationType;
		return (val - 1) switch
		{
			3 => "Dimension", 
			5 => "Note", 
			4 => "Geometric tolerance", 
			6 => "Surface finish symbol", 
			1 => "Datum feature symbol", 
			2 => "Datum target", 
			7 => "Weld symbol", 
			16 => "Weld bead", 
			12 => "Center mark", 
			14 => "Centerline", 
			0 => "Cosmetic thread", 
			9 => "Dowel pin symbol", 
			11 => "Block", 
			13 => "Table", 
			10 => "Leader", 
			8 => "Custom symbol", 
			15 => "Datum origin", 
			17 => "Revision cloud", 
			_ => "Annotation (type " + annotationType + ")", 
		};
	}
}
