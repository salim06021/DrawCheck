using System;
using System.Linq;
using DrawCheck.Core;
using Xunit;

namespace DrawCheck.Tests;

public class HtmlReportTests
{
    private static readonly DateTime When = new DateTime(2026, 12, 5, 14, 30, 0);

    private static CheckReport Sample() => new CheckReport("03_R2 <modified>.SLDDRW", @"C:\testdata\03.SLDDRW", new[]
    {
        new RuleResult("R2", "Dimensions modified by hand", new[]
        {
            new CheckItem(CheckStatus.Error, "Dimension D1@Sketch1: value replaced by text (no <DIM> in the dimension text), shows \"100\".", "Sheet1", "Drawing View1"),
            new CheckItem(CheckStatus.Ok, "5 dimensions checked, 4 showing their model value."),
        }),
    }, new[] { "R4" });

    [Theory]
    [InlineData(CheckStatus.Ok, "OK")]
    [InlineData(CheckStatus.Error, "ERROR")]
    [InlineData(CheckStatus.Unverifiable, "UNVERIFIABLE")]
    public void Status_text(CheckStatus status, string expected)
    {
        Assert.Equal(expected, HtmlReport.StatusText(status));
    }

    [Fact]
    public void Drawing_report_has_header_summary_and_encoded_results()
    {
        string html = HtmlReport.Build(Sample(), "SOLIDWORKS 2026 (revision 34.2.1)", When);

        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("<title>DrawCheck - 03_R2 &lt;modified&gt;.SLDDRW</title>", html);
        Assert.Contains("<tr><td><b>Date</b></td><td>2026-12-05 14:30</td></tr>", html);
        Assert.Contains("<tr><td><b>SOLIDWORKS</b></td><td>SOLIDWORKS 2026 (revision 34.2.1)</td></tr>", html);
        Assert.Contains("<tr><td><b>Disabled rules</b></td><td>R4</td></tr>", html);
        Assert.Contains("<p class=\"summary\">1 error, 0 unverifiable</p>", html);
        Assert.Contains("<h2>R2 - Dimensions modified by hand : <span class=\"ERROR\">ERROR</span></h2>", html);
        Assert.Contains("<tr><td class=\"s ERROR\">ERROR</td><td>Sheet1</td><td>Drawing View1</td><td>Dimension D1@Sketch1: value replaced by text (no &lt;DIM&gt; in the dimension text), shows &quot;100&quot;.</td></tr>", html);
        Assert.DoesNotContain("<DIM>", html);
        Assert.EndsWith("</body></html>" + Environment.NewLine, html);
    }

    [Fact]
    public void Unsaved_drawing_is_said()
    {
        CheckReport r = new CheckReport("Draw1", "", new RuleResult[0]);
        Assert.Contains("<td>(not saved)</td>", HtmlReport.Build(r, "x", When));
    }

    [Fact]
    public void Folder_report_lists_each_drawing_and_its_detail()
    {
        FolderRun run = new FolderRun(@"C:\Plans", false, 2, new[]
        {
            new DrawingRun(@"C:\Plans\a.SLDDRW", "a.SLDDRW", Sample(), null, 2, true),
            new DrawingRun(@"C:\Plans\b.SLDDRW", "b.SLDDRW", null, "file not found", 0.1, false),
        }, false, 2.1, new[] { "b.SLDDRW: still open" });

        string html = HtmlReport.BuildFolder(run, "SOLIDWORKS 2026", When);

        Assert.Contains("<td>C:\\Plans (subfolders not included)</td>", html);
        Assert.Contains("<td>b.SLDDRW: still open</td>", html);
        Assert.Contains("<p class=\"summary\">2 drawings: 0 OK, 1 with errors, 1 unverifiable</p>", html);
        Assert.Contains("<tr><td><a href=\"#d0\">a.SLDDRW</a></td><td class=\"s ERROR\">ERROR</td><td>1</td><td>0</td><td>R2</td></tr>", html);
        Assert.Contains("<p class=\"UNVERIFIABLE\">Not checked: file not found</p>", html);
        Assert.Contains("(already open in SOLIDWORKS: checked as it was)", html);
        Assert.Contains("<h3>R2 - Dimensions modified by hand", html);
    }

    [Fact]
    public void Folder_report_without_safety_issue_says_so()
    {
        FolderRun run = new FolderRun(@"C:\Plans", true, 0, new DrawingRun[0], false, 0, new string[0]);
        string html = HtmlReport.BuildFolder(run, "x", When);
        Assert.Contains("OK: no document left open by DrawCheck, no drawing marked as needing to be saved", html);
        Assert.Contains("(subfolders included)", html);
    }
}

public class SwVersionTests
{
    [Theory]
    [InlineData("32.1.0", 2024)]
    [InlineData("34.2.1", 2026)]
    [InlineData("28", 2020)]
    [InlineData("8.0", 2000)]
    public void Release_year(string revision, int year)
    {
        Assert.Equal(year, SwVersion.ReleaseYear(revision));
    }

    [Theory]
    [InlineData("7.0")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("x.1")]
    [InlineData("-32")]
    public void Unknown_revision(string revision)
    {
        Assert.Null(SwVersion.ReleaseYear(revision));
    }

    [Fact]
    public void Describe()
    {
        Assert.Equal("SOLIDWORKS 2024 (revision 32.1.0)", SwVersion.Describe("32.1.0"));
        Assert.Equal("SOLIDWORKS (revision 'abc')", SwVersion.Describe("abc"));
    }
}

public class SolidWorksLocatorTests
{
    private static SolidWorksLocator.Install I(int year, string folder) => new SolidWorksLocator.Install(year, folder);

    [Theory]
    [InlineData("SOLIDWORKS 2024", 2024)]
    [InlineData("solidworks 2020", 2020)]
    public void Year_of_registry_key(string key, int year)
    {
        Assert.Equal(year, SolidWorksLocator.YearOf(key));
    }

    [Theory]
    [InlineData("SOLIDWORKS 2024 SP1")]
    [InlineData("Licenses")]
    [InlineData(null)]
    public void Other_registry_keys_are_ignored(string key)
    {
        Assert.Null(SolidWorksLocator.YearOf(key));
    }

    [Fact]
    public void Chooses_the_newest_install_from_2020_whose_interop_exists()
    {
        var installs = new[] { I(2019, @"C:\SW2019"), I(2024, @"C:\SW2024"), I(2026, @"C:\SW2026"), I(2025, "") };
        string chosen = SolidWorksLocator.Choose(installs, path => !path.StartsWith(@"C:\SW2026", StringComparison.Ordinal));
        Assert.Equal(@"C:\SW2024\api\redist", chosen);
    }

    [Fact]
    public void Older_than_2020_is_never_chosen()
    {
        Assert.Null(SolidWorksLocator.Choose(new[] { I(2019, @"C:\SW2019") }, _ => true));
        Assert.Null(SolidWorksLocator.Choose(Enumerable.Empty<SolidWorksLocator.Install>(), _ => true));
    }

    [Fact]
    public void Looks_for_the_sldworks_interop_in_api_redist()
    {
        string probed = null;
        SolidWorksLocator.Choose(new[] { I(2024, @"C:\SW") }, p => { probed = p; return true; });
        Assert.Equal(@"C:\SW\api\redist\SolidWorks.Interop.sldworks.dll", probed);
    }
}
