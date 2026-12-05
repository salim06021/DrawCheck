using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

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
		IModelDoc2 modelDoc = null;
		bool flag = false;
		try
		{
			modelDoc = app.GetOpenDocumentByName(path) as IModelDoc2;
			if (modelDoc == null)
			{
				modelDoc = OpenHidden(app, path, out var error);
				if (modelDoc == null)
				{
					return new DrawingRun(path, relative, null, error, stopwatch.Elapsed.TotalSeconds, wasAlreadyOpen: false);
				}
				flag = true;
			}
			string error2;
			DrawingContext drawingContext = DrawingContext.TryCreate(app, modelDoc, out error2);
			if (drawingContext == null)
			{
				return new DrawingRun(path, relative, null, error2, stopwatch.Elapsed.TotalSeconds, !flag);
			}
			bool saveFlag = modelDoc.GetSaveFlag();
			CheckReport report = CheckEngine.Run(drawingContext, config);
			if (modelDoc.GetSaveFlag() != saveFlag)
			{
				safety.Add(relative + ": the check changed its \"needs saving\" flag.");
			}
			return new DrawingRun(path, relative, report, null, stopwatch.Elapsed.TotalSeconds, !flag);
		}
		catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))
		{
			string text = ((ex is COMException) ? ("SOLIDWORKS call failed (COM error 0x" + ((COMException)ex).ErrorCode.ToString("X8") + "): " + ex.Message) : (ex.GetType().Name + ": " + ex.Message));
			return new DrawingRun(path, relative, null, "The check could not run: " + text, stopwatch.Elapsed.TotalSeconds, modelDoc != null && !flag);
		}
		finally
		{
			if (flag)
			{
				try
				{
					app.CloseDoc(modelDoc.GetTitle());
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
		bool documentVisible = app.GetDocumentVisible((int)swDocumentTypes_e.swDocDRAWING);
		int Errors = 0;
		int Warnings = 0;
		IModelDoc2 modelDoc;
		try
		{
			app.DocumentVisible(Visible: false, (int)swDocumentTypes_e.swDocDRAWING);
			modelDoc = app.OpenDoc6(path, (int)swDocumentTypes_e.swDocDRAWING, (int)(swOpenDocOptions_e.swOpenDocOptions_Silent | swOpenDocOptions_e.swOpenDocOptions_ReadOnly), "", ref Errors, ref Warnings);
		}
		finally
		{
			app.DocumentVisible(documentVisible, (int)swDocumentTypes_e.swDocDRAWING);
		}
		error = ((modelDoc == null) ? ("SOLIDWORKS could not open the drawing read-only: " + LoadErrorText(Errors)) : null);
		return modelDoc;
	}

	public static string LoadErrorText(int code)
	{
		if ((code & (int)swFileLoadError_e.swFileWithSameTitleAlreadyOpen) != 0)
		{
			return "a document with the same name is already open in SOLIDWORKS (load error 0x10000). Close it and check again.";
		}
		if ((code & (int)swFileLoadError_e.swFileNotFoundError) != 0)
		{
			return "file not found (load error 0x2).";
		}
		if ((code & (int)swFileLoadError_e.swFutureVersion) != 0)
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
