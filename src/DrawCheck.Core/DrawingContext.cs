using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core;

public sealed class DrawingContext
{
	private IReadOnlyList<SheetInfo> _sheets;

	private readonly List<IModelDoc2> _openedByDrawCheck = new List<IModelDoc2>();

	public ISldWorks App { get; }

	public IModelDoc2 Doc { get; }

	public IDrawingDoc Drawing { get; }

	public string Title { get; }

	public string Path { get; }

	public IReadOnlyList<SheetInfo> Sheets
	{
		get
		{
			if (_sheets == null)
			{
				_sheets = ReadSheets();
			}
			return _sheets;
		}
	}

	private DrawingContext(ISldWorks app, IModelDoc2 doc)
	{
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Expected O, but got Unknown
		App = app;
		Doc = doc;
		Drawing = (IDrawingDoc)doc;
		Title = doc.GetTitle();
		Path = doc.GetPathName();
	}

	public static DrawingContext TryCreate(ISldWorks app, IModelDoc2 doc, out string error)
	{
		if (doc == null)
		{
			error = "No document is open in SOLIDWORKS.";
			return null;
		}
		if (doc.GetType() != 3)
		{
			error = "The active document \"" + doc.GetTitle() + "\" is not a drawing.";
			return null;
		}
		error = null;
		return new DrawingContext(app, doc);
	}

	private IReadOnlyList<SheetInfo> ReadSheets()
	{
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_008c: Expected O, but got Unknown
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e8: Expected O, but got Unknown
		if (!(Drawing.GetSheetNames() is object[] array) || array.Length == 0)
		{
			throw new InvalidOperationException("IDrawingDoc.GetSheetNames returned no sheet.");
		}
		object[] obj = (Drawing.GetViews() as object[]) ?? throw new InvalidOperationException("IDrawingDoc.GetViews returned nothing.");
		Dictionary<string, List<ViewInfo>> dictionary = new Dictionary<string, List<ViewInfo>>(StringComparer.Ordinal);
		Dictionary<string, ViewInfo> dictionary2 = new Dictionary<string, ViewInfo>(StringComparer.Ordinal);
		object[] array2 = obj;
		for (int i = 0; i < array2.Length; i++)
		{
			if (!(array2[i] is object[] array3) || array3.Length == 0)
			{
				throw new InvalidOperationException("IDrawingDoc.GetViews returned an empty sheet entry.");
			}
			IView val = (IView)array3[0];
			if (val.Type != 1)
			{
				throw new InvalidOperationException("IDrawingDoc.GetViews: first element is not a sheet.");
			}
			string name = val.GetName2();
			if (dictionary.ContainsKey(name))
			{
				throw new InvalidOperationException("Two sheets are named \"" + name + "\".");
			}
			List<ViewInfo> list = new List<ViewInfo>();
			for (int j = 1; j < array3.Length; j++)
			{
				list.Add(ReadView((IView)array3[j]));
			}
			dictionary.Add(name, list);
			dictionary2.Add(name, new ViewInfo(val, name, string.Empty, null, string.Empty, isSheet: true));
		}
		List<SheetInfo> list2 = new List<SheetInfo>();
		array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			string text = (string)array2[i];
			if (!dictionary.TryGetValue(text, out var value))
			{
				throw new InvalidOperationException("Sheet \"" + text + "\" was not found in IDrawingDoc.GetViews.");
			}
			list2.Add(new SheetInfo((ISheet)(object)Drawing[text], text, dictionary2[text], value));
		}
		if (list2.Count != dictionary.Count)
		{
			throw new InvalidOperationException("IDrawingDoc.GetViews and GetSheetNames disagree on the number of sheets.");
		}
		return list2.AsReadOnly();
	}

	public void LoadMissingModels()
	{
		Dictionary<string, IModelDoc2> dictionary = new Dictionary<string, IModelDoc2>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, string> dictionary2 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (SheetInfo sheet in Sheets)
		{
			foreach (ViewInfo view in sheet.Views)
			{
				if (!view.HasModel)
				{
					continue;
				}
				if (view.Model == null)
				{
					if (!dictionary.ContainsKey(view.ModelName) && !dictionary2.ContainsKey(view.ModelName))
					{
						bool opened;
						string problem;
						IModelDoc2 val = OpenPart(view.ModelName, out opened, out problem);
						if (val != null)
						{
							dictionary[view.ModelName] = val;
							if (opened)
							{
								_openedByDrawCheck.Add(val);
							}
						}
						else
						{
							dictionary2[view.ModelName] = problem;
						}
					}
					if (dictionary.TryGetValue(view.ModelName, out var value))
					{
						view.Model = value;
						view.LoadedByDrawCheck = _openedByDrawCheck.Contains(value);
					}
					else
					{
						view.ModelProblem = dictionary2[view.ModelName];
					}
				}
				if (view.Model != null && view.Configuration.Length == 0 && view.Model.GetConfigurationNames() is object[] array && array.Length == 1)
				{
					view.Configuration = (string)array[0];
				}
			}
		}
	}

	public void ReleaseLoadedModels()
	{
		foreach (IModelDoc2 item in _openedByDrawCheck)
		{
			try
			{
				App.CloseDoc(item.GetTitle());
			}
			catch (COMException)
			{
			}
		}
		_openedByDrawCheck.Clear();
	}

	private IModelDoc2 OpenPart(string path, out bool opened, out string problem)
	{
		opened = false;
		if (!string.Equals(System.IO.Path.GetExtension(path), ".sldprt", StringComparison.OrdinalIgnoreCase))
		{
			problem = "Model \"" + path + "\" is not loaded in SOLIDWORKS. DrawCheck loads parts automatically, not assemblies: open the assembly, then check again.";
			return null;
		}
		if (!File.Exists(path))
		{
			problem = "Model \"" + path + "\" is not loaded in SOLIDWORKS and the file was not found.";
			return null;
		}
		object openDocumentByName = App.GetOpenDocumentByName(path);
		IModelDoc2 val = (IModelDoc2)((openDocumentByName is IModelDoc2) ? openDocumentByName : null);
		if (val != null)
		{
			problem = null;
			return val;
		}
		bool documentVisible = App.GetDocumentVisible(1);
		int num = 0;
		int num2 = 0;
		IModelDoc2 val2;
		try
		{
			App.DocumentVisible(false, 1);
			val2 = (IModelDoc2)(object)App.OpenDoc6(path, 1, 3, "", ref num, ref num2);
		}
		finally
		{
			App.DocumentVisible(documentVisible, 1);
		}
		if (val2 == null)
		{
			problem = "Model \"" + path + "\" is not loaded in SOLIDWORKS, and DrawCheck could not open it read-only (load error code " + num + ").";
			return null;
		}
		opened = true;
		problem = null;
		return val2;
	}

	private static ViewInfo ReadView(IView view)
	{
		string name = view.GetName2();
		string modelName = view.GetReferencedModelName() ?? string.Empty;
		string configuration = view.ReferencedConfiguration ?? string.Empty;
		IModelDoc2 referencedDocument = (IModelDoc2)(object)view.ReferencedDocument;
		IView val = view;
		int num = 0;
		while (referencedDocument == null && num < 20)
		{
			object baseView = val.GetBaseView();
			val = (IView)((baseView is IView) ? baseView : null);
			if (val == null)
			{
				break;
			}
			referencedDocument = (IModelDoc2)(object)val.ReferencedDocument;
			num++;
		}
		return new ViewInfo(view, name, modelName, referencedDocument, configuration, isSheet: false);
	}
}
