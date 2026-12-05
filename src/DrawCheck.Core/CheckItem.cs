using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core;

public sealed class CheckItem
{
	public CheckStatus Status { get; }

	public string Message { get; }

	public string Sheet { get; }

	public string View { get; }

	public IAnnotation Annotation { get; }

	public string TargetSheet { get; }

	public CheckItem(CheckStatus status, string message, string sheet = null, string view = null, IAnnotation annotation = null, string targetSheet = null)
	{
		Status = status;
		Message = message;
		Sheet = sheet;
		View = view;
		Annotation = annotation;
		TargetSheet = targetSheet ?? sheet;
	}
}
