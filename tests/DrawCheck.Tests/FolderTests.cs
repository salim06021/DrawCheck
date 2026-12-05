using System;
using System.Globalization;
using System.IO;
using System.Linq;
using DrawCheck.Core;
using Xunit;

namespace DrawCheck.Tests;

public class FolderTests
{
    private static CheckReport Report(params RuleResult[] results) => new CheckReport("A", "A", results);

    private static RuleResult Rule(string id, params CheckStatus[] items) =>
        new RuleResult(id, "T", items.Select(s => new CheckItem(s, s.ToString())));

    private static FolderRun SampleRun(bool cancelled = false) => new FolderRun(@"C:\Plans", true, 3, new[]
    {
        new DrawingRun(@"C:\Plans\a.SLDDRW", "a.SLDDRW", Report(Rule("R1", CheckStatus.Ok)), null, 1.25, false),
        new DrawingRun(@"C:\Plans\sub\b;c.SLDDRW", @"sub\b;c.SLDDRW", Report(Rule("R1", CheckStatus.Error), Rule("R3", CheckStatus.Error, CheckStatus.Unverifiable)), null, 2.0, true),
        new DrawingRun(@"C:\Plans\d.SLDDRW", "d.SLDDRW", null, "SOLIDWORKS could not open the drawing read-only: file not found (load error 0x2).", 0.5, false),
    }, cancelled, 3.75, new string[0]);

    [Fact]
    public void Drawing_status_and_counts()
    {
        FolderRun run = SampleRun();
        Assert.Equal(CheckStatus.Ok, run.Drawings[0].Status);
        Assert.Equal(CheckStatus.Error, run.Drawings[1].Status);
        Assert.Equal("R1, R3", run.Drawings[1].RulesInError);
        Assert.Equal(2, run.Drawings[1].ErrorCount);
        Assert.Equal(1, run.Drawings[1].UnverifiableCount);
    }

    [Fact]
    public void A_drawing_that_could_not_be_checked_is_unverifiable()
    {
        DrawingRun d = SampleRun().Drawings[2];
        Assert.Equal(CheckStatus.Unverifiable, d.Status);
        Assert.Equal(0, d.ErrorCount);
        Assert.Equal(1, d.UnverifiableCount);
        Assert.Equal(string.Empty, d.RulesInError);
    }

    [Fact]
    public void Folder_summary()
    {
        Assert.Equal("3 drawings: 1 OK, 1 with errors, 1 unverifiable", SampleRun().SummaryText);
        Assert.Equal("1 drawing: 1 OK, 0 with errors, 0 unverifiable", FolderCheck.SummaryText(1, 1, 0, 0, false, 1));
        Assert.Equal("12 drawings: 10 OK, 2 with errors, 0 unverifiable (cancelled: 12 of 50 checked)", FolderCheck.SummaryText(12, 10, 2, 0, true, 50));
    }

    [Theory]
    [InlineData(3.75, 3, "Total 3.8 s, 1.3 s per drawing")]
    [InlineData(125.0, 50, "Total 2 min 05 s, 2.5 s per drawing")]
    [InlineData(0.0, 0, "Total 0.0 s, no drawing")]
    public void Time_text(double seconds, int count, string expected)
    {
        Assert.Equal(expected, FolderCheck.TimeText(seconds, count));
    }

    [Theory]
    [InlineData(0x10000 | 0x1, "a document with the same name is already open in SOLIDWORKS (load error 0x10000). Close it and check again.")]
    [InlineData(0x2, "file not found (load error 0x2).")]
    [InlineData(0x2000, "the file was saved with a newer version of SOLIDWORKS (load error 0x2000).")]
    [InlineData(0x1, "load error code 1 (swFileLoadError_e).")]
    public void Load_error_text(int code, string expected)
    {
        Assert.Equal(expected, FolderCheck.LoadErrorText(code));
    }

    [Fact]
    public void Finds_drawings_sorted_without_temporary_files()
    {
        string root = Path.Combine(Path.GetTempPath(), "DrawCheckTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "sub"));
        try
        {
            foreach (string f in new[] { "b.SLDDRW", "A.slddrw", "~$A.slddrw", "part.SLDPRT", "notes.slddrw.bak", @"sub\c.SLDDRW" })
            {
                File.WriteAllText(Path.Combine(root, f), "");
            }

            Assert.Equal(new[] { "A.slddrw", "b.SLDDRW" }, FolderCheck.FindDrawings(root, false).Select(Path.GetFileName));
            Assert.Equal(new[] { "A.slddrw", "b.SLDDRW", @"sub\c.SLDDRW" }, FolderCheck.FindDrawings(root, true).Select(p => p.Substring(root.Length + 1)));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Csv_uses_the_list_separator_and_decimal_symbol_of_the_culture()
    {
        string fr = FolderCsv.Build(SampleRun(), new CultureInfo("fr-FR", false));
        string[] lines = fr.Split(new[] { "\r\n" }, StringSplitOptions.None);

        Assert.Equal("Drawing;Path;Status;Errors;Unverifiable;Rules in error;Seconds;Not checked because", lines[0]);
        Assert.Equal("a.SLDDRW;C:\\Plans\\a.SLDDRW;OK;0;0;;1,3;", lines[1]);
        Assert.Equal("\"sub\\b;c.SLDDRW\";\"C:\\Plans\\sub\\b;c.SLDDRW\";ERROR;2;1;R1, R3;2,0;", lines[2]);
        Assert.Equal("d.SLDDRW;C:\\Plans\\d.SLDDRW;UNVERIFIABLE;0;1;;0,5;SOLIDWORKS could not open the drawing read-only: file not found (load error 0x2).", lines[3]);
        Assert.Equal("", lines[4]);

        string en = FolderCsv.Build(SampleRun(), new CultureInfo("en-US", false));
        Assert.StartsWith("Drawing,Path,Status", en);
        Assert.Contains("\"R1, R3\",2.0,", en);
    }

    [Theory]
    [InlineData(null, ";", "")]
    [InlineData("plain", ";", "plain")]
    [InlineData("a;b", ";", "\"a;b\"")]
    [InlineData("say \"hi\"", ",", "\"say \"\"hi\"\"\"")]
    [InlineData("two\nlines", ";", "\"two\nlines\"")]
    public void Csv_field_quoting(string value, string separator, string expected)
    {
        Assert.Equal(expected, FolderCsv.Field(value, separator));
    }
}
