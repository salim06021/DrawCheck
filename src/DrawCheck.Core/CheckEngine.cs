using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using DrawCheck.Core.Rules;

namespace DrawCheck.Core;

public static class CheckEngine
{
	public static IReadOnlyList<IRule> AllRules { get; } = new List<IRule>
	{
		new R1TitleBlockProperties(),
		new R2ModifiedDimensions(),
		new R3DanglingAnnotations(),
		new R4UnderDefinedSketches(),
		new R5ToleranceNote()
	}.AsReadOnly();

	public static CheckReport Run(DrawingContext drawing, DrawCheckConfig config, IEnumerable<IRule> rules = null)
	{
		List<RuleResult> list = new List<RuleResult>();
		List<string> list2 = new List<string>();
		try
		{
			try
			{
				drawing.LoadMissingModels();
			}
			catch (Exception ex) when (ex is COMException || ex is InvalidComObjectException || ex is InvalidOperationException)
			{
			}
			foreach (IRule item in rules ?? AllRules)
			{
				if (config.IsEnabled(item.Id))
				{
					list.Add(RunRule(item, drawing, config));
				}
				else
				{
					list2.Add(item.Id);
				}
			}
		}
		finally
		{
			drawing.ReleaseLoadedModels();
		}
		return new CheckReport(drawing.Title, drawing.Path, list, list2);
	}

	public static RuleResult RunRule(IRule rule, DrawingContext drawing, DrawCheckConfig config)
	{
		List<CheckItem> items;
		try
		{
			items = (rule.Run(drawing, config) ?? Enumerable.Empty<CheckItem>()).ToList();
		}
		catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
		{
			items = new List<CheckItem>
			{
				new CheckItem(CheckStatus.Unverifiable, "The check could not run: " + Describe(ex))
			};
		}
		return new RuleResult(rule.Id, rule.Title, items);
	}

	internal static string Describe(Exception ex)
	{
		if (ex is COMException ex2)
		{
			return "SOLIDWORKS call failed (COM error 0x" + ex2.ErrorCode.ToString("X8") + "): " + ex2.Message;
		}
		return ex.GetType().Name + ": " + ex.Message;
	}
}
