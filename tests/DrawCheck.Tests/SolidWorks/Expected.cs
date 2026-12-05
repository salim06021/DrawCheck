using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace DrawCheck.Tests.Integration;

/// <summary>Expected result of one test drawing, read from testdata/expected.json.</summary>
public sealed class ExpectedDrawing
{
    public string File { get; set; }

    public Dictionary<string, int> Errors { get; set; } = new Dictionary<string, int>();

    public Dictionary<string, string[]> ErrorSheets { get; set; } = new Dictionary<string, string[]>();

    public override string ToString() => File;
}

public static class Expected
{
    public static string RepositoryRoot
    {
        get
        {
            DirectoryInfo dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null && !System.IO.File.Exists(Path.Combine(dir.FullName, "DrawCheck.sln")))
            {
                dir = dir.Parent;
            }
            return dir?.FullName ?? throw new InvalidOperationException("DrawCheck.sln not found above " + AppDomain.CurrentDomain.BaseDirectory);
        }
    }

    public static string TestDataFolder => Path.Combine(RepositoryRoot, "testdata");

    public static IReadOnlyList<ExpectedDrawing> Load()
    {
        string json = System.IO.File.ReadAllText(Path.Combine(TestDataFolder, "expected.json"));
        var root = (IDictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
        var list = new List<ExpectedDrawing>();
        foreach (IDictionary<string, object> d in (IEnumerable)root["drawings"])
        {
            var e = new ExpectedDrawing { File = (string)d["file"] };
            foreach (var kv in (IDictionary<string, object>)d["errors"])
            {
                e.Errors[kv.Key] = (int)kv.Value;
            }
            if (d.TryGetValue("errorSheets", out object sheets))
            {
                foreach (var kv in (IDictionary<string, object>)sheets)
                {
                    e.ErrorSheets[kv.Key] = ((IEnumerable)kv.Value).Cast<string>().ToArray();
                }
            }
            list.Add(e);
        }
        return list;
    }

    /// <summary>Test drawing file names, for [MemberData].</summary>
    public static IEnumerable<object[]> DrawingNames => Load().Select(e => new object[] { e.File });
}
