using DrawCheck.Core;
using SolidWorks.Interop.swconst;
using Xunit;

namespace DrawCheck.Tests;

public class DimensionCheckTests
{
    private static DimensionFacts Facts(string name = "D1@Sketch1", bool showsValue = true, string text = "") =>
        new DimensionFacts { Name = name, ShowsValue = showsValue, Text = text };

    [Fact]
    public void Model_value_is_ok()
    {
        Assert.Equal(CheckStatus.Ok, DimensionCheck.Evaluate(Facts(), out string d));
        Assert.Equal("Dimension D1@Sketch1 shows its model value.", d);
    }

    [Fact]
    public void Text_without_DIM_is_an_error()
    {
        Assert.Equal(CheckStatus.Error, DimensionCheck.Evaluate(Facts(showsValue: false, text: " 100 "), out string d));
        Assert.Equal("Dimension D1@Sketch1: value replaced by text (no <DIM> in the dimension text), shows \"100\".", d);
    }

    [Fact]
    public void Overridden_value_is_an_error_shown_in_mm()
    {
        DimensionFacts f = Facts();
        f.IsOverridden = true;
        f.OverrideValue = 0.012;
        f.DimensionType = (int)swDimensionType_e.swLinearDimension;

        Assert.Equal(CheckStatus.Error, DimensionCheck.Evaluate(f, out string d));
        Assert.Equal("Dimension D1@Sketch1: value overridden, shows 12 mm.", d);
    }

    [Fact]
    public void Both_problems_are_listed()
    {
        DimensionFacts f = Facts(showsValue: false, text: "X");
        f.IsOverridden = true;
        f.OverrideValue = 0.1;
        f.DimensionType = (int)swDimensionType_e.swDiameterDimension;

        Assert.Equal(CheckStatus.Error, DimensionCheck.Evaluate(f, out string d));
        Assert.Equal("Dimension D1@Sketch1: value replaced by text (no <DIM> in the dimension text), shows \"X\"; value overridden, shows 100 mm.", d);
    }

    [Fact]
    public void Hole_callout_text_is_unverifiable()
    {
        DimensionFacts f = Facts(showsValue: false);
        f.IsHoleCallout = true;

        Assert.Equal(CheckStatus.Unverifiable, DimensionCheck.Evaluate(f, out string d));
        Assert.StartsWith("Dimension D1@Sketch1 is a hole callout: the API cannot tell", d);
    }

    [Fact]
    public void Overridden_hole_callout_is_an_error()
    {
        DimensionFacts f = Facts(showsValue: false);
        f.IsHoleCallout = true;
        f.IsOverridden = true;
        f.OverrideValue = 0.005;
        f.DimensionType = (int)swDimensionType_e.swDiameterDimension;

        Assert.Equal(CheckStatus.Error, DimensionCheck.Evaluate(f, out string d));
        Assert.Equal("Dimension D1@Sketch1: value overridden, shows 5 mm. Its text was not checked (hole callout).", d);
    }

    [Theory]
    [InlineData((int)swDimensionType_e.swOrdinateDimension, 0.0254, "25.4 mm")]
    [InlineData((int)swDimensionType_e.swHorLinearDimension, 1.0, "1000 mm")]
    [InlineData((int)swDimensionType_e.swArcLengthDimension, 0.0000015, "0.0015 mm")]
    [InlineData((int)swDimensionType_e.swAngularDimension, 0.5, "0.5 (unit not verified for this dimension type)")]
    [InlineData((int)swDimensionType_e.swChamferDimension, 2.0, "2 (unit not verified for this dimension type)")]
    public void FormatOverride(int type, double value, string expected)
    {
        Assert.Equal(expected, DimensionCheck.FormatOverride(value, type));
    }

    [Theory]
    [InlineData(null, "Unnamed dimension")]
    [InlineData("  ", "Unnamed dimension")]
    [InlineData(" RD1@Drawing View1 ", "Dimension RD1@Drawing View1")]
    public void Label(string name, string expected)
    {
        Assert.Equal(expected, DimensionCheck.Label(name));
    }
}

public class SketchCheckTests
{
    [Theory]
    [InlineData(swConstrainedStatus_e.swFullyConstrained, CheckStatus.Ok, "fully defined")]
    [InlineData(swConstrainedStatus_e.swUnderConstrained, CheckStatus.Error, "under defined")]
    [InlineData(swConstrainedStatus_e.swOverConstrained, CheckStatus.Error, "over defined")]
    [InlineData(swConstrainedStatus_e.swNoSolution, CheckStatus.Error, "no solution found")]
    [InlineData(swConstrainedStatus_e.swInvalidSolution, CheckStatus.Error, "invalid solution")]
    [InlineData(swConstrainedStatus_e.swAutosolveOff, CheckStatus.Unverifiable, "status unknown (automatic solve is off)")]
    [InlineData(swConstrainedStatus_e.swUnknownConstraint, CheckStatus.Unverifiable, "status unknown")]
    [InlineData((swConstrainedStatus_e)42, CheckStatus.Unverifiable, "unknown status code 42")]
    public void Evaluate(swConstrainedStatus_e status, CheckStatus expected, string state)
    {
        Assert.Equal(expected, SketchCheck.Evaluate((int)status, out string s));
        Assert.Equal(state, s);
    }

    [Theory]
    [InlineData("FlatPattern", true)]
    [InlineData("ProfileFeature", false)]
    [InlineData(null, false)]
    public void Flat_pattern_sketches_are_automatic(string ownerType, bool expected)
    {
        Assert.Equal(expected, SketchCheck.IsAutomaticFlatPatternSketch(ownerType));
    }
}
