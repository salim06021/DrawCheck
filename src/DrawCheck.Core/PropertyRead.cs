using SolidWorks.Interop.swconst;

namespace DrawCheck.Core;

public sealed class PropertyRead
{
	public PropertyReadState State { get; }

	public string RawValue { get; }

	public string ResolvedValue { get; }

	public string FailReason { get; }

	private PropertyRead(PropertyReadState state, string raw, string resolved, string failReason)
	{
		State = state;
		RawValue = raw ?? string.Empty;
		ResolvedValue = resolved ?? string.Empty;
		FailReason = failReason;
	}

	public static PropertyRead Failed(string reason)
	{
		return new PropertyRead(PropertyReadState.Failed, null, null, reason);
	}

	public static PropertyRead NotPresent()
	{
		return new PropertyRead(PropertyReadState.NotPresent, null, null, null);
	}

	public static PropertyRead FromGet6(int resultCode, string valOut, string resolvedValOut, bool wasResolved)
	{
		switch (resultCode)
		{
		case (int)swCustomInfoGetResult_e.swCustomInfoGetResult_NotPresent:
			return NotPresent();
		case (int)swCustomInfoGetResult_e.swCustomInfoGetResult_ResolvedValue:
			if (!wasResolved)
			{
				return new PropertyRead(PropertyReadState.NotResolved, valOut, resolvedValOut, null);
			}
			return new PropertyRead(PropertyReadState.Resolved, valOut, resolvedValOut, null);
		case (int)swCustomInfoGetResult_e.swCustomInfoGetResult_CachedValue:
			return new PropertyRead(PropertyReadState.NotResolved, valOut, resolvedValOut, null);
		default:
			return Failed("ICustomPropertyManager.Get6 returned an unknown result code (" + resultCode + ").");
		}
	}
}
