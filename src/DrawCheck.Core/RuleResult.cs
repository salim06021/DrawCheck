using System.Collections.Generic;
using System.Linq;

namespace DrawCheck.Core;

public sealed class RuleResult
{
	public string RuleId { get; }

	public string Title { get; }

	public IReadOnlyList<CheckItem> Items { get; }

	public CheckStatus Status
	{
		get
		{
			if (Items.Any((CheckItem i) => i.Status == CheckStatus.Error))
			{
				return CheckStatus.Error;
			}
			if (Items.Any((CheckItem i) => i.Status == CheckStatus.Unverifiable))
			{
				return CheckStatus.Unverifiable;
			}
			return CheckStatus.Ok;
		}
	}

	public RuleResult(string ruleId, string title, IEnumerable<CheckItem> items)
	{
		RuleId = ruleId;
		Title = title;
		List<CheckItem> list = ((items == null) ? new List<CheckItem>() : items.Where((CheckItem i) => i != null).ToList());
		if (list.Count == 0)
		{
			list.Add(new CheckItem(CheckStatus.Unverifiable, "The check produced no result."));
		}
		Items = list.AsReadOnly();
	}
}
