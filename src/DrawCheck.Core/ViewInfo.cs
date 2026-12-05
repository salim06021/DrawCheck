using System;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core;

public sealed class ViewInfo
{
	private ViewAnnotations _annotations;

	private Exception _annotationsError;

	public IView View { get; }

	public string Name { get; }

	public bool IsSheet { get; }

	public ViewAnnotations Annotations
	{
		get
		{
			if (_annotationsError != null)
			{
				throw _annotationsError;
			}
			if (_annotations == null)
			{
				try
				{
					_annotations = ViewAnnotations.Read(View);
				}
				catch (Exception ex) when (ex is COMException || ex is InvalidOperationException)
				{
					_annotationsError = ex;
					throw;
				}
			}
			return _annotations;
		}
	}

	public string ModelName { get; }

	public IModelDoc2 Model { get; internal set; }

	public string Configuration { get; internal set; }

	public bool LoadedByDrawCheck { get; internal set; }

	public string ModelProblem { get; internal set; }

	public string ModelLabel
	{
		get
		{
			if (Model != null)
			{
				return Model.GetTitle() + (LoadedByDrawCheck ? ", opened hidden and read-only by DrawCheck" : string.Empty);
			}
			return ModelName;
		}
	}

	public bool HasModel => !string.IsNullOrEmpty(ModelName);

	internal ViewInfo(IView view, string name, string modelName, IModelDoc2 model, string configuration, bool isSheet)
	{
		View = view;
		Name = name;
		ModelName = modelName;
		Model = model;
		Configuration = configuration;
		IsSheet = isSheet;
	}
}
