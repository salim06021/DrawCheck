using System;

namespace DrawCheck.Core;

public static class PropertyCheck
{
	public static bool IsNotSpecified(string value)
	{
		if (!TextMatch.Contains(value, "not specified"))
		{
			return TextMatch.Contains(value, "non specifie");
		}
		return true;
	}

	public static CheckStatus Evaluate(PropertyRead read, out string detail)
	{
		switch (read.State)
		{
		case PropertyReadState.NotPresent:
			detail = "is missing";
			return CheckStatus.Error;
		case PropertyReadState.Failed:
			detail = "could not be read: " + read.FailReason;
			return CheckStatus.Unverifiable;
		case PropertyReadState.NotResolved:
			if (read.RawValue.Trim().Length == 0)
			{
				detail = "is empty";
				return CheckStatus.Error;
			}
			detail = "was not evaluated by SOLIDWORKS (expression \"" + read.RawValue + "\")";
			return CheckStatus.Unverifiable;
		default:
		{
			string resolvedValue = read.ResolvedValue;
			if (resolvedValue.Trim().Length == 0)
			{
				detail = ((read.RawValue.Trim().Length == 0) ? "is empty" : ("is empty once evaluated (expression \"" + read.RawValue + "\")"));
				return CheckStatus.Error;
			}
			if (IsNotSpecified(resolvedValue))
			{
				detail = "is not specified (\"" + resolvedValue + "\")";
				return CheckStatus.Error;
			}
			detail = "= \"" + resolvedValue + "\"";
			return CheckStatus.Ok;
		}
		}
	}

	public static CheckStatus EvaluateModel(PropertyRead fileLevel, PropertyRead configLevel, string configuration, out string detail)
	{
		bool flag = fileLevel.State != PropertyReadState.NotPresent;
		bool flag2 = configLevel.State != PropertyReadState.NotPresent;
		if (!flag && !flag2)
		{
			detail = "is missing (neither in the file properties nor in configuration \"" + configuration + "\")";
			return CheckStatus.Error;
		}
		string detail2;
		if (!flag2)
		{
			CheckStatus result = Evaluate(fileLevel, out detail2);
			detail = detail2 + " (file property)";
			return result;
		}
		string detail3;
		if (!flag)
		{
			CheckStatus result2 = Evaluate(configLevel, out detail3);
			detail = detail3 + " (configuration \"" + configuration + "\")";
			return result2;
		}
		CheckStatus checkStatus = Evaluate(fileLevel, out detail2);
		CheckStatus checkStatus2 = Evaluate(configLevel, out detail3);
		string text = "file property " + detail2 + "; configuration \"" + configuration + "\" " + detail3;
		if (checkStatus == CheckStatus.Unverifiable || checkStatus2 == CheckStatus.Unverifiable)
		{
			detail = text;
			return CheckStatus.Unverifiable;
		}
		if (checkStatus == CheckStatus.Error && checkStatus2 == CheckStatus.Error)
		{
			detail = text;
			return CheckStatus.Error;
		}
		if (checkStatus == CheckStatus.Ok && checkStatus2 == CheckStatus.Ok && string.Equals(fileLevel.ResolvedValue, configLevel.ResolvedValue, StringComparison.Ordinal))
		{
			detail = detail2 + " (file property and configuration \"" + configuration + "\")";
			return CheckStatus.Ok;
		}
		detail = "is defined twice with different values (" + text + "): cannot tell which one the drawing shows";
		return CheckStatus.Unverifiable;
	}
}
