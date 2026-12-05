using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;

namespace DrawCheck.Core;

public sealed class ViewInfo
{
	private IReadOnlyList<IDisplayDimension> _dimensions;

	private Exception _dimensionsError;

	private IReadOnlyList<IAnnotation> _otherAnnotations;

	private Exception _otherAnnotationsError;

	public IView View { get; }

	public string Name { get; }

	public bool IsSheet { get; }

	/// <summary>The display dimensions of the view, read once (a failure is thrown again on every read).</summary>
	public IReadOnlyList<IDisplayDimension> Dimensions => ReadOnce(ref _dimensions, ref _dimensionsError, ViewAnnotations.ReadDimensions);

	/// <summary>The other annotations of the view, read once, apart from the dimensions (see ViewAnnotations).</summary>
	public IReadOnlyList<IAnnotation> OtherAnnotations => ReadOnce(ref _otherAnnotations, ref _otherAnnotationsError, ViewAnnotations.ReadOthers);

	private T ReadOnce<T>(ref T value, ref Exception error, Func<IView, T> read) where T : class
	{
		if (error != null)
		{
			throw error;
		}
		if (value == null)
		{
			try
			{
				value = read(View);
			}
			catch (Exception ex) when (ex is COMException || ex is InvalidOperationException)
			{
				error = ex;
				throw;
			}
		}
		return value;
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
