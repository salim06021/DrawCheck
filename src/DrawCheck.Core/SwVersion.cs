using System.Globalization;

namespace DrawCheck.Core;

public static class SwVersion
{
	public static int? ReleaseYear(string revisionNumber)
	{
		if (string.IsNullOrWhiteSpace(revisionNumber))
		{
			return null;
		}
		if (!int.TryParse(revisionNumber.Trim().Split('.')[0], NumberStyles.None, CultureInfo.InvariantCulture, out var result))
		{
			return null;
		}
		if (result < 8)
		{
			return null;
		}
		return result + 1992;
	}

	public static string Describe(string revisionNumber)
	{
		int? num = ReleaseYear(revisionNumber);
		if (!num.HasValue)
		{
			return "SOLIDWORKS (revision '" + revisionNumber + "')";
		}
		return "SOLIDWORKS " + num.Value.ToString(CultureInfo.InvariantCulture) + " (revision " + revisionNumber + ")";
	}
}
