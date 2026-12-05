using System.Collections.Generic;

namespace DrawCheck.Core;

public interface IRule
{
	string Id { get; }

	string Title { get; }

	IEnumerable<CheckItem> Run(DrawingContext drawing, DrawCheckConfig config);
}
