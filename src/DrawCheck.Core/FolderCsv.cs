using System;
using System.Globalization;
using System.Text;

namespace DrawCheck.Core;

public static class FolderCsv
{
	public static string Build(FolderRun run)
	{
		return Build(run, CultureInfo.CurrentCulture);
	}

	public static string Build(FolderRun run, CultureInfo culture)
	{
		string separator = Separator(culture);
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(string.Join(separator, "Drawing", "Path", "Status", "Errors", "Unverifiable", "Rules in error", "Seconds", "Not checked because")).Append("\r\n");
		foreach (DrawingRun drawing in run.Drawings)
		{
			stringBuilder.Append(string.Join(separator, Field(drawing.RelativePath, separator), Field(drawing.Path, separator), HtmlReport.StatusText(drawing.Status), drawing.ErrorCount.ToString(culture), drawing.UnverifiableCount.ToString(culture), Field(drawing.RulesInError, separator), Field(drawing.Seconds.ToString("0.0", culture), separator), Field(drawing.FailReason, separator))).Append("\r\n");
		}
		return stringBuilder.ToString();
	}

	public static string Separator(CultureInfo culture)
	{
		string listSeparator = culture.TextInfo.ListSeparator;
		if (!string.IsNullOrEmpty(listSeparator))
		{
			return listSeparator;
		}
		return ";";
	}

	public static string Field(string value, string separator)
	{
		if (string.IsNullOrEmpty(value))
		{
			return string.Empty;
		}
		if (value.IndexOf(separator, StringComparison.Ordinal) < 0 && value.IndexOfAny(new char[3] { '"', '\r', '\n' }) < 0)
		{
			return value;
		}
		return "\"" + value.Replace("\"", "\"\"") + "\"";
	}
}
