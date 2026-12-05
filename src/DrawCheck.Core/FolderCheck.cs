using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core;

public static class FolderCheck
{
	public static IList<string> FindDrawings(string folder, bool includeSubfolders)
	{
		return (from p in Directory.GetFiles(folder, "*.slddrw", includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
			where !Path.GetFileName(p).StartsWith("~$", StringComparison.Ordinal)
			where string.Equals(Path.GetExtension(p), ".slddrw", StringComparison.OrdinalIgnoreCase)
			select p).OrderBy((string p) => p, StringComparer.OrdinalIgnoreCase).ToList();
	}

	public static string SummaryText(int checkedCount, int ok, int errors, int unverifiable, bool cancelled, int found)
	{
		string text = checkedCount + ((checkedCount == 1) ? " drawing: " : " drawings: ") + ok + " OK, " + errors + " with errors, " + unverifiable + " unverifiable";
		if (cancelled)
		{
			text = text + " (cancelled: " + checkedCount + " of " + found + " checked)";
		}
		return text;
	}

	public static string TimeText(double totalSeconds, int count)
	{
		TimeSpan timeSpan = TimeSpan.FromSeconds(totalSeconds);
		string text = ((timeSpan.TotalMinutes >= 1.0) ? ((int)timeSpan.TotalMinutes + " min " + timeSpan.Seconds.ToString("00", CultureInfo.InvariantCulture) + " s") : (totalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s"));
		string text2 = ((count > 0) ? ((totalSeconds / (double)count).ToString("0.0", CultureInfo.InvariantCulture) + " s per drawing") : "no drawing");
		return "Total " + text + ", " + text2;
	}

	public static FolderRun Run(ISldWorks app, string folder, bool includeSubfolders, DrawCheckConfig config, Action<int, int, string> progress, Func<bool> cancelRequested)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		IList<string> list = FindDrawings(folder, includeSubfolders);
		List<DrawingRun> list2 = new List<DrawingRun>();
		List<string> list3 = new List<string>();
		int documentCount = app.GetDocumentCount();
		bool cancelled = false;
		for (int i = 0; i < list.Count; i++)
		{
			string path = list[i];
			string text = Relative(folder, path);
			progress?.Invoke(i + 1, list.Count, text);
			list2.Add(CheckOne(app, path, text, config, list3));
			if (cancelRequested != null && cancelRequested() && i < list.Count - 1)
			{
				cancelled = true;
				break;
			}
		}
		int documentCount2 = app.GetDocumentCount();
		if (documentCount2 > documentCount)
		{
			list3.Add(documentCount2 - documentCount + " more document(s) open in SOLIDWORKS than before the run (documents you opened meanwhile also count).");
		}
		stopwatch.Stop();
		return new FolderRun(folder, includeSubfolders, list.Count, list2, cancelled, stopwatch.Elapsed.TotalSeconds, list3);
	}

	private static DrawingRun CheckOne(ISldWorks app, string path, string relative, DrawCheckConfig config, List<string> safety)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		IModelDoc2 val = null;
		bool flag = false;
		try
		{
			object openDocumentByName = app.GetOpenDocumentByName(path);
			val = (IModelDoc2)((openDocumentByName is IModelDoc2) ? openDocumentByName : null);
			if (val == null)
			{
				val = OpenHidden(app, path, out var error);
				if (val == null)
				{
					return new DrawingRun(path, relative, null, error, stopwatch.Elapsed.TotalSeconds, wasAlreadyOpen: false);
				}
				flag = true;
			}
			string error2;
			DrawingContext drawingContext = DrawingContext.TryCreate(app, val, out error2);
			if (drawingContext == null)
			{
				return new DrawingRun(path, relative, null, error2, stopwatch.Elapsed.TotalSeconds, !flag);
			}
			bool saveFlag = val.GetSaveFlag();
			CheckReport report = CheckEngine.Run(drawingContext, config);
			if (val.GetSaveFlag() != saveFlag)
			{
				safety.Add(relative + ": the check changed its \"needs saving\" flag.");
			}
			return new DrawingRun(path, relative, report, null, stopwatch.Elapsed.TotalSeconds, !flag);
		}
		catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
		{
			string text = ((ex is COMException) ? ("SOLIDWORKS call failed (COM error 0x" + ((COMException)ex).ErrorCode.ToString("X8") + "): " + ex.Message) : (ex.GetType().Name + ": " + ex.Message));
			return new DrawingRun(path, relative, null, "The check could not run: " + text, stopwatch.Elapsed.TotalSeconds, val != null && !flag);
		}
		finally
		{
			if (flag)
			{
				try
				{
					app.CloseDoc(val.GetTitle());
					if (app.GetOpenDocumentByName(path) != null)
					{
						safety.Add(relative + ": still open after DrawCheck closed it. Close it without saving.");
					}
				}
				catch (COMException ex2)
				{
					safety.Add(relative + ": could not be closed (" + ex2.Message + "). Close it without saving.");
				}
			}
		}
	}

	private static IModelDoc2 OpenHidden(ISldWorks app, string path, out string error)
	{
		bool documentVisible = app.GetDocumentVisible(3);
		int code = 0;
		int num = 0;
		IModelDoc2 val;
		try
		{
			app.DocumentVisible(false, 3);
			val = (IModelDoc2)(object)app.OpenDoc6(path, 3, 3, "", ref code, ref num);
		}
		finally
		{
			app.DocumentVisible(documentVisible, 3);
		}
		error = ((val == null) ? ("SOLIDWORKS could not open the drawing read-only: " + LoadErrorText(code)) : null);
		return val;
	}

	public static string LoadErrorText(int code)
	{
		if ((code & 0x10000) != 0)
		{
			return "a document with the same name is already open in SOLIDWORKS (load error 0x10000). Close it and check again.";
		}
		if ((code & 2) != 0)
		{
			return "file not found (load error 0x2).";
		}
		if ((code & 0x2000) != 0)
		{
			return "the file was saved with a newer version of SOLIDWORKS (load error 0x2000).";
		}
		return "load error code " + code + " (swFileLoadError_e).";
	}

	private static string Relative(string folder, string path)
	{
		string text = folder.TrimEnd('\\') + "\\";
		if (!path.StartsWith(text, StringComparison.OrdinalIgnoreCase))
		{
			return path;
		}
		return path.Substring(text.Length);
	}
}
