using System.Collections.Generic;
using System.Linq;

namespace DrawCheck.Core;

public sealed class FolderRun
{
	public string Folder { get; }

	public bool IncludeSubfolders { get; }

	public int Found { get; }

	public IReadOnlyList<DrawingRun> Drawings { get; }

	public bool Cancelled { get; }

	public double TotalSeconds { get; }

	public IReadOnlyList<string> SafetyIssues { get; }

	public int OkCount => Drawings.Count((DrawingRun d) => d.Status == CheckStatus.Ok);

	public int ErrorCount => Drawings.Count((DrawingRun d) => d.Status == CheckStatus.Error);

	public int UnverifiableCount => Drawings.Count((DrawingRun d) => d.Status == CheckStatus.Unverifiable);

	public string SummaryText => FolderCheck.SummaryText(Drawings.Count, OkCount, ErrorCount, UnverifiableCount, Cancelled, Found);

	public string TimeText => FolderCheck.TimeText(TotalSeconds, Drawings.Count);

	public FolderRun(string folder, bool includeSubfolders, int found, IList<DrawingRun> drawings, bool cancelled, double totalSeconds, IList<string> safetyIssues)
	{
		Folder = folder;
		IncludeSubfolders = includeSubfolders;
		Found = found;
		Drawings = drawings.ToList().AsReadOnly();
		Cancelled = cancelled;
		TotalSeconds = totalSeconds;
		SafetyIssues = safetyIssues.ToList().AsReadOnly();
	}
}
