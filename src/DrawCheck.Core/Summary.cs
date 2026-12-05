using System.Collections.Generic;
using System.Linq;

namespace DrawCheck.Core;

public static class Summary
{
	public static int CountItems(IEnumerable<RuleResult> results, CheckStatus status)
	{
		return results.SelectMany((RuleResult r) => r.Items).Count((CheckItem i) => i.Status == status);
	}

	public static string Text(int errors, int unverifiable)
	{
		if (errors == 0 && unverifiable == 0)
		{
			return "No errors, nothing unverifiable";
		}
		return errors + ((errors == 1) ? " error" : " errors") + ", " + unverifiable + " unverifiable";
	}
}
