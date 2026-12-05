using DrawCheck.Core;
using Xunit;

namespace DrawCheck.Tests;

public class PropertyCheckTests
{
    private static PropertyRead Resolved(string raw, string resolved) => PropertyRead.FromGet6(2, raw, resolved, true);

    [Fact]
    public void FromGet6_not_present()
    {
        Assert.Equal(PropertyReadState.NotPresent, PropertyRead.FromGet6(1, "x", "x", true).State);
    }

    [Fact]
    public void FromGet6_resolved_or_not()
    {
        Assert.Equal(PropertyReadState.Resolved, PropertyRead.FromGet6(2, "a", "b", true).State);
        Assert.Equal(PropertyReadState.NotResolved, PropertyRead.FromGet6(2, "a", "b", false).State);
        Assert.Equal(PropertyReadState.NotResolved, PropertyRead.FromGet6(0, "a", "b", true).State);
    }

    [Fact]
    public void FromGet6_unknown_code_fails()
    {
        PropertyRead r = PropertyRead.FromGet6(9, null, null, true);
        Assert.Equal(PropertyReadState.Failed, r.State);
        Assert.Equal("ICustomPropertyManager.Get6 returned an unknown result code (9).", r.FailReason);
        Assert.Equal(string.Empty, r.RawValue);
    }

    [Theory]
    [InlineData("Not specified", true)]
    [InlineData("<not specified>", true)]
    [InlineData("Non spécifié", true)]
    [InlineData("NON SPECIFIE", true)]
    [InlineData("AISI 304", false)]
    public void IsNotSpecified(string value, bool expected)
    {
        Assert.Equal(expected, PropertyCheck.IsNotSpecified(value));
    }

    [Fact]
    public void Missing_is_an_error()
    {
        Assert.Equal(CheckStatus.Error, PropertyCheck.Evaluate(PropertyRead.NotPresent(), out string d));
        Assert.Equal("is missing", d);
    }

    [Fact]
    public void Read_failure_is_unverifiable()
    {
        Assert.Equal(CheckStatus.Unverifiable, PropertyCheck.Evaluate(PropertyRead.Failed("boom"), out string d));
        Assert.Equal("could not be read: boom", d);
    }

    [Fact]
    public void Resolved_value_is_ok()
    {
        Assert.Equal(CheckStatus.Ok, PropertyCheck.Evaluate(Resolved("\"SW-Material@P.SLDPRT\"", "AISI 304"), out string d));
        Assert.Equal("= \"AISI 304\"", d);
    }

    [Fact]
    public void Empty_value_is_an_error()
    {
        Assert.Equal(CheckStatus.Error, PropertyCheck.Evaluate(Resolved(" ", ""), out string d));
        Assert.Equal("is empty", d);
    }

    [Fact]
    public void Empty_once_evaluated_is_an_error()
    {
        Assert.Equal(CheckStatus.Error, PropertyCheck.Evaluate(Resolved("$PRP:\"X\"", " "), out string d));
        Assert.Equal("is empty once evaluated (expression \"$PRP:\"X\"\")", d);
    }

    [Fact]
    public void Not_specified_is_an_error()
    {
        Assert.Equal(CheckStatus.Error, PropertyCheck.Evaluate(Resolved("\"SW-Material@P.SLDPRT\"", "Not specified"), out string d));
        Assert.Equal("is not specified (\"Not specified\")", d);
    }

    [Fact]
    public void Not_resolved_empty_is_an_error()
    {
        Assert.Equal(CheckStatus.Error, PropertyCheck.Evaluate(PropertyRead.FromGet6(0, "", "", false), out string d));
        Assert.Equal("is empty", d);
    }

    [Fact]
    public void Not_resolved_expression_is_unverifiable()
    {
        Assert.Equal(CheckStatus.Unverifiable, PropertyCheck.Evaluate(PropertyRead.FromGet6(0, "$PRP:\"X\"", "", false), out string d));
        Assert.Equal("was not evaluated by SOLIDWORKS (expression \"$PRP:\"X\"\")", d);
    }

    [Fact]
    public void Model_property_missing_everywhere_is_an_error()
    {
        Assert.Equal(CheckStatus.Error, PropertyCheck.EvaluateModel(PropertyRead.NotPresent(), PropertyRead.NotPresent(), "Default", out string d));
        Assert.Equal("is missing (neither in the file properties nor in configuration \"Default\")", d);
    }

    [Fact]
    public void Model_property_at_file_level_only()
    {
        Assert.Equal(CheckStatus.Ok, PropertyCheck.EvaluateModel(Resolved("A", "A"), PropertyRead.NotPresent(), "Default", out string d));
        Assert.Equal("= \"A\" (file property)", d);
    }

    [Fact]
    public void Model_property_in_configuration_only()
    {
        Assert.Equal(CheckStatus.Error, PropertyCheck.EvaluateModel(PropertyRead.NotPresent(), Resolved("", ""), "Default", out string d));
        Assert.Equal("is empty (configuration \"Default\")", d);
    }

    [Fact]
    public void Model_property_same_value_in_both_is_ok()
    {
        Assert.Equal(CheckStatus.Ok, PropertyCheck.EvaluateModel(Resolved("A", "A"), Resolved("A", "A"), "Default", out string d));
        Assert.Equal("= \"A\" (file property and configuration \"Default\")", d);
    }

    [Fact]
    public void Model_property_with_two_different_values_is_unverifiable()
    {
        Assert.Equal(CheckStatus.Unverifiable, PropertyCheck.EvaluateModel(Resolved("A", "A"), Resolved("B", "B"), "Default", out string d));
        Assert.Equal("is defined twice with different values (file property = \"A\"; configuration \"Default\" = \"B\"): cannot tell which one the drawing shows", d);
    }

    [Fact]
    public void Model_property_ok_in_one_and_empty_in_the_other_is_unverifiable()
    {
        Assert.Equal(CheckStatus.Unverifiable, PropertyCheck.EvaluateModel(Resolved("A", "A"), Resolved("", ""), "Default", out _));
    }

    [Fact]
    public void Model_property_empty_in_both_is_an_error()
    {
        Assert.Equal(CheckStatus.Error, PropertyCheck.EvaluateModel(Resolved("", ""), Resolved("", ""), "Default", out string d));
        Assert.Equal("file property is empty; configuration \"Default\" is empty", d);
    }

    [Fact]
    public void Model_property_unreadable_in_one_is_unverifiable()
    {
        Assert.Equal(CheckStatus.Unverifiable, PropertyCheck.EvaluateModel(PropertyRead.Failed("x"), Resolved("A", "A"), "Default", out _));
    }
}
