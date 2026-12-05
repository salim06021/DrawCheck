using System;

namespace DrawCheck.Core;

public sealed class ConfigException : Exception
{
	public ConfigException(string message)
		: base(message)
	{
	}
}
