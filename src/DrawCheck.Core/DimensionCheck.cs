using System;
using System.Collections.Generic;
using System.Globalization;
using SolidWorks.Interop.swconst;

namespace DrawCheck.Core;

public static class DimensionCheck
{
	private static readonly int[] LengthTypes = new int[12]
	{
		(int)swDimensionType_e.swOrdinateDimension,
		(int)swDimensionType_e.swLinearDimension,
		(int)swDimensionType_e.swArcLengthDimension,
		(int)swDimensionType_e.swRadialDimension,
		(int)swDimensionType_e.swDiameterDimension,
		(int)swDimensionType_e.swHorOrdinateDimension,
		(int)swDimensionType_e.swVertOrdinateDimension,
		(int)swDimensionType_e.swZAxisDimension,
		(int)swDimensionType_e.swHorLinearDimension,
		(int)swDimensionType_e.swVertLinearDimension,
		(int)swDimensionType_e.swRadialLinearDimension,
		(int)swDimensionType_e.swDiametricLinearDimension
	};

	public static string FormatOverride(double value, int dimensionType)
	{
		if (Array.IndexOf(LengthTypes, dimensionType) >= 0)
		{
			return (value * 1000.0).ToString("0.######", CultureInfo.InvariantCulture) + " mm";
		}
		return value.ToString("G", CultureInfo.InvariantCulture) + " (unit not verified for this dimension type)";
	}

	public static string Label(string name)
	{
		if (!string.IsNullOrWhiteSpace(name))
		{
			return "Dimension " + name.Trim();
		}
		return "Unnamed dimension";
	}

	public static CheckStatus Evaluate(DimensionFacts d, out string detail)
	{
		List<string> list = new List<string>();
		if (!d.IsHoleCallout && !d.ShowsValue)
		{
			list.Add("value replaced by text (no <DIM> in the dimension text), shows \"" + (d.Text ?? string.Empty).Trim() + "\"");
		}
		if (d.IsOverridden)
		{
			list.Add("value overridden, shows " + FormatOverride(d.OverrideValue, d.DimensionType));
		}
		string text = Label(d.Name);
		if (list.Count > 0)
		{
			detail = text + ": " + string.Join("; ", list) + (d.IsHoleCallout ? ". Its text was not checked (hole callout)." : ".");
			return CheckStatus.Error;
		}
		if (d.IsHoleCallout)
		{
			detail = text + " is a hole callout: the API cannot tell whether its text was replaced (the help says IDisplayDimension.GetText does not support hole callouts).";
			return CheckStatus.Unverifiable;
		}
		detail = text + " shows its model value.";
		return CheckStatus.Ok;
	}
}
