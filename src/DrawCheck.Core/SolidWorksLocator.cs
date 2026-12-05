using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DrawCheck.Core;

public static class SolidWorksLocator
{
	public sealed class Install
	{
		public int Year { get; }

		public string Folder { get; }

		public Install(int year, string folder)
		{
			Year = year;
			Folder = folder;
		}
	}

	public const int MinimumYear = 2020;

	private const string ProbeDll = "SolidWorks.Interop.sldworks.dll";

	private static string _redist;

	public static bool Register(out string message)
	{
		string text = Choose(ReadRegistry(), File.Exists);
		if (text == null)
		{
			message = "No SOLIDWORKS " + 2020 + " or later was found on this PC (registry HKLM\\SOFTWARE\\SolidWorks\\SOLIDWORKS yyyy\\Setup, value \"SolidWorks Folder\", then api\\redist\\SolidWorks.Interop.sldworks.dll). DrawCheck needs SOLIDWORKS to be installed.";
			return false;
		}
		_redist = text;
		AppDomain.CurrentDomain.AssemblyResolve += Resolve;
		message = text;
		return true;
	}

	public static string Choose(IEnumerable<Install> installs, Func<string, bool> fileExists)
	{
		foreach (Install item in from i in installs
			where i.Year >= 2020 && !string.IsNullOrEmpty(i.Folder)
			orderby i.Year descending
			select i)
		{
			string text = Path.Combine(item.Folder, "api", "redist");
			if (fileExists(Path.Combine(text, "SolidWorks.Interop.sldworks.dll")))
			{
				return text;
			}
		}
		return null;
	}

	public static int? YearOf(string keyName)
	{
		Match match = Regex.Match(keyName ?? string.Empty, "^SOLIDWORKS (\\d{4})$", RegexOptions.IgnoreCase);
		if (!match.Success)
		{
			return null;
		}
		return int.Parse(match.Groups[1].Value);
	}

	private static IEnumerable<Install> ReadRegistry()
	{
		List<Install> list = new List<Install>();
		using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
		using RegistryKey registryKey2 = registryKey.OpenSubKey("SOFTWARE\\SolidWorks");
		if (registryKey2 == null)
		{
			return list;
		}
		string[] subKeyNames = registryKey2.GetSubKeyNames();
		foreach (string text in subKeyNames)
		{
			int? num = YearOf(text);
			if (!num.HasValue)
			{
				continue;
			}
			using RegistryKey registryKey3 = registryKey2.OpenSubKey(text + "\\Setup");
			string text2 = ((registryKey3 == null) ? null : (registryKey3.GetValue("SolidWorks Folder") as string));
			if (!string.IsNullOrEmpty(text2))
			{
				list.Add(new Install(num.Value, text2));
			}
		}
		return list;
	}

	private static Assembly Resolve(object sender, ResolveEventArgs args)
	{
		string name = new AssemblyName(args.Name).Name;
		if (!name.StartsWith("SolidWorks.Interop.", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		string text = Path.Combine(_redist, name + ".dll");
		if (!File.Exists(text))
		{
			return null;
		}
		return Assembly.LoadFrom(text);
	}
}
