using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DrawCheck.Core;
using Xunit;

namespace DrawCheck.Tests;

public class ResultTests
{
    private static CheckItem Item(CheckStatus s) => new CheckItem(s, s.ToString());

    [Theory]
    [InlineData(0, 0, "No errors, nothing unverifiable")]
    [InlineData(1, 0, "1 error, 0 unverifiable")]
    [InlineData(3, 1, "3 errors, 1 unverifiable")]
    [InlineData(0, 2, "0 errors, 2 unverifiable")]
    public void Summary_text(int errors, int unverifiable, string expected)
    {
        Assert.Equal(expected, Summary.Text(errors, unverifiable));
    }

    [Fact]
    public void Rule_without_items_is_unverifiable()
    {
        RuleResult r = new RuleResult("R1", "Title", null);
        Assert.Equal(CheckStatus.Unverifiable, r.Status);
        Assert.Equal("The check produced no result.", Assert.Single(r.Items).Message);
    }

    [Fact]
    public void Null_items_are_dropped()
    {
        RuleResult r = new RuleResult("R1", "Title", new[] { null, Item(CheckStatus.Ok) });
        Assert.Equal(CheckStatus.Ok, Assert.Single(r.Items).Status);
    }

    [Fact]
    public void Error_wins_over_unverifiable_which_wins_over_ok()
    {
        Assert.Equal(CheckStatus.Error, new RuleResult("R", "T", new[] { Item(CheckStatus.Ok), Item(CheckStatus.Unverifiable), Item(CheckStatus.Error) }).Status);
        Assert.Equal(CheckStatus.Unverifiable, new RuleResult("R", "T", new[] { Item(CheckStatus.Ok), Item(CheckStatus.Unverifiable) }).Status);
        Assert.Equal(CheckStatus.Ok, new RuleResult("R", "T", new[] { Item(CheckStatus.Ok), Item(CheckStatus.Ok) }).Status);
    }

    [Fact]
    public void Report_counts_items_of_all_rules()
    {
        CheckReport report = new CheckReport("A.SLDDRW", @"C:\A.SLDDRW", new[]
        {
            new RuleResult("R1", "T", new[] { Item(CheckStatus.Error), Item(CheckStatus.Error), Item(CheckStatus.Ok) }),
            new RuleResult("R2", "T", new[] { Item(CheckStatus.Unverifiable), Item(CheckStatus.Error) }),
        }, new[] { "R4" });

        Assert.Equal(3, report.ErrorCount);
        Assert.Equal(1, report.UnverifiableCount);
        Assert.Equal("3 errors, 1 unverifiable", report.SummaryText);
        Assert.Equal(new[] { "R4" }, report.DisabledRuleIds);
    }

    [Fact]
    public void Item_target_sheet_defaults_to_its_sheet()
    {
        Assert.Equal("Sheet1", new CheckItem(CheckStatus.Error, "m", "Sheet1").TargetSheet);
        Assert.Equal("Sheet2", new CheckItem(CheckStatus.Error, "m", "Sheet1", targetSheet: "Sheet2").TargetSheet);
        Assert.Null(new CheckItem(CheckStatus.Error, "m").TargetSheet);
    }

    private sealed class FakeRule : IRule
    {
        private readonly Func<IEnumerable<CheckItem>> _run;
        public FakeRule(Func<IEnumerable<CheckItem>> run) { _run = run; }
        public string Id => "RX";
        public string Title => "Fake";
        public IEnumerable<CheckItem> Run(DrawingContext drawing, DrawCheckConfig config) => _run();
    }

    [Fact]
    public void A_rule_that_throws_is_unverifiable_never_ok()
    {
        RuleResult r = CheckEngine.RunRule(new FakeRule(() => throw new InvalidOperationException("no sheet")), null, null);
        Assert.Equal(CheckStatus.Unverifiable, r.Status);
        Assert.Equal("The check could not run: InvalidOperationException: no sheet", Assert.Single(r.Items).Message);
    }

    [Fact]
    public void A_failed_SOLIDWORKS_call_shows_its_COM_error()
    {
        RuleResult r = CheckEngine.RunRule(new FakeRule(() => throw new COMException("busy", unchecked((int)0x80010105))), null, null);
        Assert.Equal("The check could not run: SOLIDWORKS call failed (COM error 0x80010105): busy", Assert.Single(r.Items).Message);
    }

    [Fact]
    public void A_rule_returning_nothing_is_unverifiable()
    {
        RuleResult r = CheckEngine.RunRule(new FakeRule(() => null), null, null);
        Assert.Equal(CheckStatus.Unverifiable, r.Status);
        Assert.Equal("RX", r.RuleId);
        Assert.Equal("Fake", r.Title);
    }

    [Fact]
    public void Engine_lists_the_five_rules_in_order()
    {
        Assert.Equal(new[] { "R1", "R2", "R3", "R4", "R5" }, System.Linq.Enumerable.Select(CheckEngine.AllRules, r => r.Id));
    }
}
