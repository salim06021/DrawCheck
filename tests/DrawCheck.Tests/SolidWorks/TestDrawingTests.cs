using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DrawCheck.Core;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using Xunit;
using Xunit.Abstractions;

namespace DrawCheck.Tests.Integration;

/// <summary>
/// Opens each test drawing of testdata/ read-only in the running SOLIDWORKS, runs the checks and compares
/// with testdata/expected.json. The drawings are built from TEST_DRAWINGS.md, by hand or with
/// tools/GenerateTestData (they are not in git).
/// </summary>
[Collection(SolidWorksCollection.Name)]
[Trait("Category", "SolidWorks")]
public sealed class TestDrawingTests
{
    private readonly SolidWorksFixture _sw;
    private readonly ITestOutputHelper _out;

    public TestDrawingTests(SolidWorksFixture sw, ITestOutputHelper output)
    {
        _sw = sw;
        _out = output;
    }

    [Fact]
    public void Connects_to_the_running_SOLIDWORKS()
    {
        ISldWorks app = _sw.RequireApp();
        _out.WriteLine(SwVersion.Describe(app.RevisionNumber()));
        Assert.True(SwVersion.ReleaseYear(app.RevisionNumber()) >= SolidWorksLocator.MinimumYear);
    }

    [Theory]
    [MemberData(nameof(Expected.DrawingNames), MemberType = typeof(Expected))]
    public void Drawing_opened_normally(string file)
    {
        Check(file, detailingMode: false);
    }

    [Theory]
    [MemberData(nameof(Expected.DrawingNames), MemberType = typeof(Expected))]
    public void Drawing_opened_in_detailing_mode(string file)
    {
        Check(file, detailingMode: true);
    }

    [Fact]
    public void Folder_mode_gives_the_same_results()
    {
        ISldWorks app = _sw.RequireApp();
        IReadOnlyList<ExpectedDrawing> expected = Expected.Load();
        RequireFiles(expected);

        FolderRun run = FolderCheck.Run(app, Expected.TestDataFolder, false, _sw.Config, null, null);
        _out.WriteLine(run.SummaryText + " - " + run.TimeText);

        Assert.Empty(run.SafetyIssues);
        var failures = new List<string>();
        foreach (ExpectedDrawing e in expected)
        {
            DrawingRun d = run.Drawings.SingleOrDefault(r => string.Equals(r.RelativePath, e.File, StringComparison.OrdinalIgnoreCase));
            if (d == null || d.Report == null)
            {
                failures.Add(e.File + ": not checked (" + (d?.FailReason ?? "not found by folder mode") + ")");
                continue;
            }
            failures.AddRange(Compare(e, d.Report).Select(f => e.File + ": " + f));
        }
        Assert.True(failures.Count == 0, string.Join(System.Environment.NewLine, failures));
    }

    private void Check(string file, bool detailingMode)
    {
        ISldWorks app = _sw.RequireApp();
        ExpectedDrawing expected = Expected.Load().Single(e => e.File == file);
        RequireFiles(new[] { expected });
        string path = Path.Combine(Expected.TestDataFolder, file);

        Assert.Null(app.GetOpenDocumentByName(path));
        IModelDoc2 doc = OpenHidden(app, path, detailingMode);
        try
        {
            DrawingContext drawing = DrawingContext.TryCreate(app, doc, out string error);
            Assert.True(drawing != null, error);
            bool saveFlag = doc.GetSaveFlag();

            CheckReport report = CheckEngine.Run(drawing, _sw.Config);
            _out.WriteLine(Describe(report));

            Assert.Equal(saveFlag, doc.GetSaveFlag());
            List<string> failures = Compare(expected, report);
            Assert.True(failures.Count == 0, string.Join(System.Environment.NewLine, failures));
        }
        finally
        {
            app.CloseDoc(doc.GetTitle());
        }
        Assert.Null(app.GetOpenDocumentByName(path));
    }

    // Once, right after the test drawings were generated, every OpenDoc6 returned null with no load error
    // (errors = 0) for a short while; the next run passed. Cause not found: such a refusal is retried.
    private const int OpenAttempts = 5;
    private static readonly TimeSpan OpenRetryDelay = TimeSpan.FromSeconds(2);

    private IModelDoc2 OpenHidden(ISldWorks app, string path, bool detailingMode)
    {
        int options = (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_ReadOnly);
        if (detailingMode)
        {
            options |= (int)swOpenDocOptions_e.swOpenDocOptions_OpenDetailingMode;
        }
        int errors = 0;
        IModelDoc2 doc = null;
        for (int attempt = 1; attempt <= OpenAttempts; attempt++)
        {
            bool visible = app.GetDocumentVisible((int)swDocumentTypes_e.swDocDRAWING);
            errors = 0;
            int warnings = 0;
            try
            {
                app.DocumentVisible(false, (int)swDocumentTypes_e.swDocDRAWING);
                doc = app.OpenDoc6(path, (int)swDocumentTypes_e.swDocDRAWING, options, "", ref errors, ref warnings);
            }
            finally
            {
                app.DocumentVisible(visible, (int)swDocumentTypes_e.swDocDRAWING);
            }
            if (doc != null || errors != 0)
            {
                break;
            }
            _out.WriteLine("OpenDoc6 returned no document and no load error (attempt " + attempt + " of " + OpenAttempts + ")"
                + (attempt < OpenAttempts ? ", retrying in " + OpenRetryDelay.TotalSeconds + " s." : "."));
            if (attempt < OpenAttempts)
            {
                System.Threading.Thread.Sleep(OpenRetryDelay);
            }
        }
        Assert.True(doc != null, "SOLIDWORKS could not open " + path + ": " + FolderCheck.LoadErrorText(errors));
        return doc;
    }

    private static void RequireFiles(IEnumerable<ExpectedDrawing> drawings)
    {
        string[] missing = drawings.Select(d => d.File).Where(f => !File.Exists(Path.Combine(Expected.TestDataFolder, f))).ToArray();
        Assert.True(missing.Length == 0, "Test drawing(s) not found in " + Expected.TestDataFolder + ": " + string.Join(", ", missing) + ". Build them from testdata/TEST_DRAWINGS.md.");
    }

    private static List<string> Compare(ExpectedDrawing expected, CheckReport report)
    {
        var failures = new List<string>();
        foreach (KeyValuePair<string, int> rule in expected.Errors)
        {
            RuleResult result = report.Results.SingleOrDefault(r => r.RuleId == rule.Key);
            if (result == null)
            {
                failures.Add(rule.Key + ": not run (disabled in drawcheck.config.json?)");
                continue;
            }
            List<CheckItem> errors = result.Items.Where(i => i.Status == CheckStatus.Error).ToList();
            if (errors.Count != rule.Value)
            {
                failures.Add(rule.Key + ": " + errors.Count + " error(s), expected " + rule.Value);
            }
            if (rule.Value == 0 && result.Status != CheckStatus.Ok)
            {
                failures.Add(rule.Key + ": " + HtmlReport.StatusText(result.Status) + ", expected OK");
            }
            if (expected.ErrorSheets.TryGetValue(rule.Key, out string[] sheets))
            {
                string[] actual = errors.Select(i => i.Sheet).ToArray();
                if (!actual.SequenceEqual(sheets))
                {
                    failures.Add(rule.Key + ": errors on sheet(s) " + string.Join(", ", actual) + ", expected " + string.Join(", ", sheets));
                }
            }
        }
        return failures;
    }

    private static string Describe(CheckReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine(report.DrawingTitle + ": " + report.SummaryText);
        foreach (RuleResult r in report.Results)
        {
            sb.AppendLine("  " + r.RuleId + " " + HtmlReport.StatusText(r.Status));
            foreach (CheckItem i in r.Items)
            {
                sb.AppendLine("    " + HtmlReport.StatusText(i.Status) + " [" + i.Sheet + " / " + i.View + "] " + i.Message);
            }
        }
        return sb.ToString();
    }
}
