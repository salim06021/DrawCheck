using System;
using System.Globalization;
using System.Text;

namespace DrawCheck.Core;

public static class TextMatch
{
	public static string Normalize(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return string.Empty;
		}
		string text2 = text.Normalize(NormalizationForm.FormD);
		StringBuilder stringBuilder = new StringBuilder(text2.Length);
		bool flag = false;
		string text3 = text2;
		foreach (char c in text3)
		{
			if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
			{
				continue;
			}
			if (char.IsWhiteSpace(c))
			{
				if (!flag && stringBuilder.Length > 0)
				{
					stringBuilder.Append(' ');
				}
				flag = true;
			}
			else
			{
				stringBuilder.Append(char.ToUpperInvariant(c));
				flag = false;
			}
		}
		return stringBuilder.ToString().TrimEnd(' ').Normalize(NormalizationForm.FormC);
	}

	public static string OneLine(string text, int maxLength)
	{
		if (string.IsNullOrEmpty(text))
		{
			return string.Empty;
		}
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		bool flag = false;
		foreach (char c in text)
		{
			if (char.IsWhiteSpace(c) || char.IsControl(c))
			{
				if (!flag && stringBuilder.Length > 0)
				{
					stringBuilder.Append(' ');
				}
				flag = true;
			}
			else
			{
				stringBuilder.Append(c);
				flag = false;
			}
		}
		string text2 = stringBuilder.ToString().TrimEnd(' ');
		if (text2.Length <= maxLength)
		{
			return text2;
		}
		return text2.Substring(0, maxLength) + "...";
	}

	public static bool Contains(string text, string keyword)
	{
		string text2 = Normalize(keyword);
		if (text2.Length == 0)
		{
			return false;
		}
		return Normalize(text).IndexOf(text2, StringComparison.Ordinal) >= 0;
	}
}
