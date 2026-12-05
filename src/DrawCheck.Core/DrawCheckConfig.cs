using System.Collections.Generic;
using System.Linq;

namespace DrawCheck.Core;

public sealed class DrawCheckConfig
{
	public static readonly string[] RuleIds = new string[5] { "R1", "R2", "R3", "R4", "R5" };

	public IReadOnlyDictionary<string, bool> Enabled { get; }

	public IReadOnlyList<RequiredProperty> RequiredProperties { get; }

	public IReadOnlyList<string> ToleranceKeywords { get; }

	public DrawCheckConfig(IDictionary<string, bool> enabled, IList<RequiredProperty> requiredProperties, IList<string> toleranceKeywords)
	{
		Enabled = new Dictionary<string, bool>(enabled);
		RequiredProperties = requiredProperties.ToList().AsReadOnly();
		ToleranceKeywords = toleranceKeywords.ToList().AsReadOnly();
	}

	public bool IsEnabled(string ruleId)
	{
		bool value;
		return Enabled.TryGetValue(ruleId, out value) && value;
	}
}
