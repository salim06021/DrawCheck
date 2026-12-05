namespace DrawCheck.Core;

public static class SketchCheck
{
	public static bool IsAutomaticFlatPatternSketch(string ownerTypeName)
	{
		return ownerTypeName == "FlatPattern";
	}

	public static CheckStatus Evaluate(int constrainedStatus, out string state)
	{
		switch (constrainedStatus)
		{
		case 3:
			state = "fully defined";
			return CheckStatus.Ok;
		case 2:
			state = "under defined";
			return CheckStatus.Error;
		case 4:
			state = "over defined";
			return CheckStatus.Error;
		case 5:
			state = "no solution found";
			return CheckStatus.Error;
		case 6:
			state = "invalid solution";
			return CheckStatus.Error;
		case 7:
			state = "status unknown (automatic solve is off)";
			return CheckStatus.Unverifiable;
		case 1:
			state = "status unknown";
			return CheckStatus.Unverifiable;
		default:
			state = "unknown status code " + constrainedStatus;
			return CheckStatus.Unverifiable;
		}
	}
}
