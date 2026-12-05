using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace DrawCheck.Core;

public static class HtmlReport
{
	public static string StatusText(CheckStatus status)
	{
		return status switch
		{
			CheckStatus.Ok => "OK", 
			CheckStatus.Error => "ERROR", 
			_ => "UNVERIFIABLE", 
		};
	}

	public static string Build(CheckReport report, string solidWorksVersion, DateTime when)
	{
		StringBuilder stringBuilder = new StringBuilder();
		Head(stringBuilder, "DrawCheck - " + report.DrawingTitle);
		stringBuilder.AppendLine("<h1>DrawCheck report</h1>");
		stringBuilder.AppendLine("<table class=\"meta\">");
		Meta(stringBuilder, "Drawing", report.DrawingTitle);
		Meta(stringBuilder, "File", string.IsNullOrEmpty(report.DrawingPath) ? "(not saved)" : report.DrawingPath);
		Meta(stringBuilder, "Date", when.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
		Meta(stringBuilder, "SOLIDWORKS", solidWorksVersion);
		if (report.DisabledRuleIds.Count > 0)
		{
			Meta(stringBuilder, "Disabled rules", string.Join(", ", report.DisabledRuleIds));
		}
		stringBuilder.AppendLine("</table>");
		stringBuilder.AppendLine("<p class=\"summary\">" + E(report.SummaryText) + "</p>");
		AppendRules(stringBuilder, report, "h2");
		stringBuilder.AppendLine("</body></html>");
		return stringBuilder.ToString();
	}

	public static string BuildFolder(FolderRun run, string solidWorksVersion, DateTime when)
	{
		StringBuilder stringBuilder = new StringBuilder();
		Head(stringBuilder, "DrawCheck - " + run.Folder);
		stringBuilder.AppendLine("<h1>DrawCheck folder report</h1>");
		stringBuilder.AppendLine("<table class=\"meta\">");
		Meta(stringBuilder, "Folder", run.Folder + (run.IncludeSubfolders ? " (subfolders included)" : " (subfolders not included)"));
		Meta(stringBuilder, "Date", when.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
		Meta(stringBuilder, "SOLIDWORKS", solidWorksVersion);
		Meta(stringBuilder, "Time", run.TimeText);
		List<string> list = run.Drawings.Where((DrawingRun d) => d.Report != null).SelectMany((DrawingRun d) => d.Report.DisabledRuleIds).Distinct()
			.ToList();
		if (list.Count > 0)
		{
			Meta(stringBuilder, "Disabled rules", string.Join(", ", list));
		}
		Meta(stringBuilder, "Read-only check", (run.SafetyIssues.Count == 0) ? "OK: no document left open by DrawCheck, no drawing marked as needing to be saved" : string.Join(" / ", run.SafetyIssues));
		stringBuilder.AppendLine("</table>");
		stringBuilder.AppendLine("<p class=\"summary\">" + E(run.SummaryText) + "</p>");
		stringBuilder.AppendLine("<table><tr><th>Drawing</th><th>Status</th><th>Errors</th><th>Unverifiable</th><th>Rules in error</th></tr>");
		for (int num = 0; num < run.Drawings.Count; num++)
		{
			DrawingRun drawingRun = run.Drawings[num];
			string text = StatusText(drawingRun.Status);
			stringBuilder.AppendLine("<tr><td><a href=\"#d" + num + "\">" + E(drawingRun.RelativePath) + "</a></td><td class=\"s " + text + "\">" + text + "</td><td>" + drawingRun.ErrorCount + "</td><td>" + drawingRun.UnverifiableCount + "</td><td>" + E(drawingRun.RulesInError) + "</td></tr>");
		}
		stringBuilder.AppendLine("</table>");
		for (int num2 = 0; num2 < run.Drawings.Count; num2++)
		{
			DrawingRun drawingRun2 = run.Drawings[num2];
			string text2 = StatusText(drawingRun2.Status);
			stringBuilder.AppendLine("<h2 id=\"d" + num2 + "\">" + E(drawingRun2.RelativePath) + " : <span class=\"" + text2 + "\">" + text2 + "</span></h2>");
			if (drawingRun2.Report == null)
			{
				stringBuilder.AppendLine("<p class=\"UNVERIFIABLE\">Not checked: " + E(drawingRun2.FailReason) + "</p>");
				continue;
			}
			stringBuilder.AppendLine("<p>" + E(drawingRun2.Report.SummaryText) + (drawingRun2.WasAlreadyOpen ? " (already open in SOLIDWORKS: checked as it was)" : "") + "</p>");
			AppendRules(stringBuilder, drawingRun2.Report, "h3");
		}
		stringBuilder.AppendLine("</body></html>");
		return stringBuilder.ToString();
	}

	private static void Head(StringBuilder sb, string title)
	{
		sb.AppendLine("<!DOCTYPE html>");
		sb.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\">");
		sb.AppendLine("<title>" + E(title) + "</title>");
		sb.AppendLine("<style>");
		sb.AppendLine("body{font-family:Segoe UI,Arial,sans-serif;margin:24px;color:#222;max-width:1100px}");
		sb.AppendLine("h1{font-size:20px;margin:0 0 8px}h2{font-size:16px;margin:20px 0 6px}h3{font-size:14px;margin:14px 0 4px}");
		sb.AppendLine("table{border-collapse:collapse;width:100%}td,th{border:1px solid #ccc;padding:4px 8px;text-align:left;vertical-align:top;font-size:13px}");
		sb.AppendLine("th{background:#f2f2f2}.meta td{border:none;padding:2px 12px 2px 0}");
		sb.AppendLine(".s{font-weight:bold;white-space:nowrap}.OK{color:#1a7f37}.ERROR{color:#c62828}.UNVERIFIABLE{color:#d97706}");
		sb.AppendLine(".summary{font-size:16px;font-weight:bold;margin:12px 0}");
		sb.AppendLine("</style></head><body>");
	}

	private static void AppendRules(StringBuilder sb, CheckReport report, string heading)
	{
		foreach (RuleResult result in report.Results)
		{
			string text = StatusText(result.Status);
			sb.AppendLine("<" + heading + ">" + E(result.RuleId + " - " + result.Title) + " : <span class=\"" + text + "\">" + text + "</span></" + heading + ">");
			sb.AppendLine("<table><tr><th>Result</th><th>Sheet</th><th>View</th><th>Detail</th></tr>");
			foreach (CheckItem item in result.Items)
			{
				string text2 = StatusText(item.Status);
				sb.AppendLine("<tr><td class=\"s " + text2 + "\">" + text2 + "</td><td>" + E(item.Sheet) + "</td><td>" + E(item.View) + "</td><td>" + E(item.Message) + "</td></tr>");
			}
			sb.AppendLine("</table>");
		}
	}

	private static void Meta(StringBuilder sb, string label, string value)
	{
		sb.AppendLine("<tr><td><b>" + E(label) + "</b></td><td>" + E(value) + "</td></tr>");
	}

	private static string E(string text)
	{
		return WebUtility.HtmlEncode(text ?? string.Empty);
	}
}
