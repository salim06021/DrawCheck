using System.Linq;

namespace DrawCheck.Core;

public sealed class DrawingRun
{
	public string Path { get; }

	public string RelativePath { get; }

	public CheckReport Report { get; }

	public string FailReason { get; }

	public double Seconds { get; }

	public bool WasAlreadyOpen { get; }

	public int ErrorCount
	{
		get
		{
			if (Report != null)
			{
				return Report.ErrorCount;
			}
			return 0;
		}
	}

	public int UnverifiableCount
	{
		get
		{
			if (Report != null)
			{
				return Report.UnverifiableCount;
			}
			return 1;
		}
	}

	public CheckStatus Status
	{
		get
		{
			if (ErrorCount <= 0)
			{
				if (UnverifiableCount <= 0)
				{
					return CheckStatus.Ok;
				}
				return CheckStatus.Unverifiable;
			}
			return CheckStatus.Error;
		}
	}

	public string RulesInError
	{
		get
		{
			if (Report != null)
			{
				return string.Join(", ", from r in Report.Results
					where r.Status == CheckStatus.Error
					select r.RuleId);
			}
			return string.Empty;
		}
	}

	public DrawingRun(string path, string relativePath, CheckReport report, string failReason, double seconds, bool wasAlreadyOpen)
	{
		Path = path;
		RelativePath = relativePath;
		Report = report;
		FailReason = failReason;
		Seconds = seconds;
		WasAlreadyOpen = wasAlreadyOpen;
	}
}
