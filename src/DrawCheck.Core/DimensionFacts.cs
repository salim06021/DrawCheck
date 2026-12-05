namespace DrawCheck.Core;

public sealed class DimensionFacts
{
	public string Name { get; set; }

	public bool IsHoleCallout { get; set; }

	public bool ShowsValue { get; set; }

	public string Text { get; set; }

	public bool IsOverridden { get; set; }

	public double OverrideValue { get; set; }

	public int DimensionType { get; set; }
}
