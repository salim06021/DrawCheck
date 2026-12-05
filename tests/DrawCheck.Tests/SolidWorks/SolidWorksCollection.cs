using System;
using DrawCheck.Core;
using SolidWorks.Interop.sldworks;
using Xunit;

namespace DrawCheck.Tests.Integration;

/// <summary>
/// All tests that drive SOLIDWORKS share one connection and run one after the other:
/// run in parallel, they get in each other's way in the same SOLIDWORKS session.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SolidWorksCollection : ICollectionFixture<SolidWorksFixture>
{
    public const string Name = "SolidWorks";
}

public sealed class SolidWorksFixture
{
    public ISldWorks App { get; }

    public string ConnectionError { get; }

    public DrawCheckConfig Config { get; }

    public SolidWorksFixture()
    {
        App = SwConnection.TryGetRunning(out string error);
        ConnectionError = error;
        Config = ConfigLoader.Load(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConfigLoader.FileName));
    }

    public ISldWorks RequireApp()
    {
        if (App == null)
        {
            throw new InvalidOperationException("Open SOLIDWORKS, close all documents, then run the tests again. " + ConnectionError);
        }
        return App;
    }
}
