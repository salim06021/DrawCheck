using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core;

public static class SwConnection
{
	public const string ProgId = "SldWorks.Application";

	public static ISldWorks TryGetRunning(out string error)
	{
		object activeObject;
		try
		{
			activeObject = Marshal.GetActiveObject("SldWorks.Application");
		}
		catch (COMException ex)
		{
			error = "SOLIDWORKS is not running, or it runs with different user rights than DrawCheck (for example 'Run as administrator'). COM error 0x" + ex.ErrorCode.ToString("X8") + ".";
			return null;
		}
		ISldWorks val = (ISldWorks)((activeObject is ISldWorks) ? activeObject : null);
		if (val == null)
		{
			error = "The running object registered as 'SldWorks.Application' is not a SOLIDWORKS application.";
			return null;
		}
		error = null;
		return val;
	}
}
