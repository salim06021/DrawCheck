using DrawCheck.Core;
using Xunit;

namespace DrawCheck.Tests;

public class ToleranceNoteCheckTests
{
    private static readonly string[] Keywords = { "ISO 2768", "ISO 22081", "GENERAL TOLERANCES", "TOLÉRANCES GÉNÉRALES" };

    [Fact]
    public void Note_on_the_sheet_is_found()
    {
        SheetNote[] notes = { new SheetNote("Title", true, "sheet format"), new SheetNote("GENERAL TOLERANCES ISO 2768-mK", false, "sheet") };

        Assert.Equal(CheckStatus.Ok, ToleranceNoteCheck.Evaluate(notes, true, Keywords, out string d));
        Assert.Equal("\"ISO 2768\" found in a note (sheet): \"GENERAL TOLERANCES ISO 2768-mK\" (2 notes read, 1 of them in the sheet format).", d);
    }

    [Fact]
    public void Note_in_the_sheet_format_counts_ignoring_case_and_accents()
    {
        SheetNote[] notes = { new SheetNote("Tolérances générales : iso 2768-m", true, "sheet format") };

        Assert.Equal(CheckStatus.Ok, ToleranceNoteCheck.Evaluate(notes, true, new[] { "TOLERANCES GENERALES" }, out string d));
        Assert.Contains("(sheet format)", d);
    }

    [Fact]
    public void Missing_note_is_an_error()
    {
        SheetNote[] notes = { new SheetNote("DRAWN BY JD", true, "sheet format") };

        Assert.Equal(CheckStatus.Error, ToleranceNoteCheck.Evaluate(notes, true, new[] { "ISO 2768", "GENERAL TOLERANCES" }, out string d));
        Assert.Equal("No note contains any of the keywords \"ISO 2768\", \"GENERAL TOLERANCES\" (1 note read, 1 of them in the sheet format).", d);
    }

    [Fact]
    public void Unreadable_sheet_format_is_unverifiable()
    {
        Assert.Equal(CheckStatus.Unverifiable, ToleranceNoteCheck.Evaluate(new SheetNote[0], true, Keywords, out string d));
        Assert.Equal("No tolerance keyword found (0 notes read, 0 of them in the sheet format), but no text of the sheet format could be read: the format may hold the note.", d);
    }

    [Fact]
    public void Hidden_sheet_format_is_said()
    {
        Assert.Equal(CheckStatus.Error, ToleranceNoteCheck.Evaluate(new[] { new SheetNote("x", false, "sheet") }, false, new[] { "ISO 2768" }, out string d));
        Assert.Equal("No note contains any of the keywords \"ISO 2768\" (1 note read, 0 of them in the sheet format; the sheet format is hidden).", d);
    }

    [Fact]
    public void Long_note_is_shortened_on_one_line()
    {
        string text = "ISO 2768\r\n" + new string('x', 100);
        ToleranceNoteCheck.Evaluate(new[] { new SheetNote(text, false, "view Drawing View1") }, true, new[] { "ISO 2768" }, out string d);
        Assert.Contains("(view Drawing View1): \"ISO 2768 " + new string('x', 71) + "...\"", d);
    }
}
