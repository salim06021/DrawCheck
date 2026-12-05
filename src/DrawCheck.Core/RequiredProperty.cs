namespace DrawCheck.Core;

public sealed class RequiredProperty
{
	public string Name { get; }

	public PropertySource Source { get; }

	public RequiredProperty(string name, PropertySource source)
	{
		Name = name;
		Source = source;
	}
}
