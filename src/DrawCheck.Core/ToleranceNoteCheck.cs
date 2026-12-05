using System.Collections.Generic;
using System.Linq;

namespace DrawCheck.Core;

public static class ToleranceNoteCheck
{
	public static CheckStatus Evaluate(IList<SheetNote> notes, bool sheetFormatVisible, IReadOnlyList<string> keywords, out string detail)
	{
		return Evaluate(notes, sheetFormatVisible, keywords, new string[0], out detail);
	}

	/// <param name="unreadable">Where the annotations could not be read ("the sheet itself", "view X"): a note may be there.</param>
	public static CheckStatus Evaluate(IList<SheetNote> notes, bool sheetFormatVisible, IReadOnlyList<string> keywords, IReadOnlyList<string> unreadable, out string detail)
	{
		int num = notes.Count((SheetNote n) => n.InSheetFormat);
		string text = notes.Count + ((notes.Count == 1) ? " note" : " notes") + " read, " + num + " of them in the sheet format";
		foreach (SheetNote note in notes)
		{
			string text2 = keywords.FirstOrDefault((string k) => TextMatch.Contains(note.Text, k));
			if (text2 != null)
			{
				detail = "\"" + text2 + "\" found in a note (" + note.Where + "): \"" + Shorten(note.Text) + "\" (" + text + ").";
				return CheckStatus.Ok;
			}
		}
		if (unreadable.Count > 0)
		{
			detail = "No tolerance keyword found (" + text + "), but the annotations of " + string.Join(", ", unreadable) + " could not be read: they may hold the note.";
			return CheckStatus.Unverifiable;
		}
		if (sheetFormatVisible && num == 0)
		{
			detail = "No tolerance keyword found (" + text + "), but no text of the sheet format could be read: the format may hold the note.";
			return CheckStatus.Unverifiable;
		}
		detail = "No note contains any of the keywords " + string.Join(", ", keywords.Select((string k) => "\"" + k + "\"")) + " (" + text + (sheetFormatVisible ? "" : "; the sheet format is hidden") + ").";
		return CheckStatus.Error;
	}

	private static string Shorten(string text)
	{
		return TextMatch.OneLine(text, 80);
	}
}
