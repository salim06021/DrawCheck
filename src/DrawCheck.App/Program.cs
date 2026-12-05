using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using DrawCheck.Core;

namespace DrawCheck.App;

internal static class Program
{
	[STAThread]
	private static void Main()
	{
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(defaultValue: false);
		if (!SolidWorksLocator.Register(out var message))
		{
			MessageBox.Show(message, "DrawCheck", MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
		else
		{
			Run();
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Run()
	{
		Application.Run(new MainForm());
	}
}
