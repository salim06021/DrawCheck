using System.Collections.Generic;
using System.Linq;

namespace DrawCheck.Core;

public sealed class CheckReport
{
	public string DrawingTitle { get; }

	public string DrawingPath { get; }

	public IReadOnlyList<RuleResult> Results { get; }

	public IReadOnlyList<string> DisabledRuleIds { get; }

	public int ErrorCount => Summary.CountItems(Results, CheckStatus.Error);

	public int UnverifiableCount => Summary.CountItems(Results, CheckStatus.Unverifiable);

	public string SummaryText => Summary.Text(ErrorCount, UnverifiableCount);

	public CheckReport(string drawingTitle, string drawingPath, IEnumerable<RuleResult> results, IEnumerable<string> disabledRuleIds = null)
	{
		DrawingTitle = drawingTitle;
		DrawingPath = drawingPath;
		Results = results.ToList().AsReadOnly();
		DisabledRuleIds = (disabledRuleIds ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
	}
}
