namespace DrawCheck.Core;

public sealed class SheetNote
{
	public string Text { get; }

	public bool InSheetFormat { get; }

	public string Where { get; }

	public SheetNote(string text, bool inSheetFormat, string where)
	{
		Text = text ?? string.Empty;
		InSheetFormat = inSheetFormat;
		Where = where;
	}
}
