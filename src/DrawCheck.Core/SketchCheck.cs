using SolidWorks.Interop.swconst;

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
		case (int)swConstrainedStatus_e.swFullyConstrained:
			state = "fully defined";
			return CheckStatus.Ok;
		case (int)swConstrainedStatus_e.swUnderConstrained:
			state = "under defined";
			return CheckStatus.Error;
		case (int)swConstrainedStatus_e.swOverConstrained:
			state = "over defined";
			return CheckStatus.Error;
		case (int)swConstrainedStatus_e.swNoSolution:
			state = "no solution found";
			return CheckStatus.Error;
		case (int)swConstrainedStatus_e.swInvalidSolution:
			state = "invalid solution";
			return CheckStatus.Error;
		case (int)swConstrainedStatus_e.swAutosolveOff:
			state = "status unknown (automatic solve is off)";
			return CheckStatus.Unverifiable;
		case (int)swConstrainedStatus_e.swUnknownConstraint:
			state = "status unknown";
			return CheckStatus.Unverifiable;
		default:
			state = "unknown status code " + constrainedStatus;
			return CheckStatus.Unverifiable;
		}
	}
}
