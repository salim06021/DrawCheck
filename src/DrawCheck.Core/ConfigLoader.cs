using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace DrawCheck.Core;

public static class ConfigLoader
{
	public const string FileName = "drawcheck.config.json";

	public static DrawCheckConfig Load(string path)
	{
		if (!File.Exists(path))
		{
			throw new ConfigException("Configuration file not found: " + path);
		}
		string json;
		try
		{
			json = File.ReadAllText(path, Encoding.UTF8);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			throw new ConfigException("Cannot read configuration file " + path + ": " + ex.Message);
		}
		try
		{
			return Parse(json);
		}
		catch (ConfigException ex2)
		{
			throw new ConfigException("Invalid configuration file " + path + ":" + Environment.NewLine + ex2.Message);
		}
	}

	public static DrawCheckConfig Parse(string json)
	{
		object value;
		try
		{
			value = new JavaScriptSerializer().DeserializeObject(json ?? string.Empty);
		}
		catch (ArgumentException ex)
		{
			throw new ConfigException("The file is not valid JSON (" + ex.Message + ").");
		}
		catch (InvalidOperationException ex2)
		{
			throw new ConfigException("The file is not valid JSON (" + ex2.Message + ").");
		}
		IDictionary<string, object> dictionary = AsObject(value, "the file");
		CheckKeys(dictionary, "the file", requireAll: true, DrawCheckConfig.RuleIds);
		Dictionary<string, bool> dictionary2 = new Dictionary<string, bool>();
		List<RequiredProperty> requiredProperties = new List<RequiredProperty>();
		List<string> toleranceKeywords = new List<string>();
		string[] ruleIds = DrawCheckConfig.RuleIds;
		foreach (string text in ruleIds)
		{
			IDictionary<string, object> obj = AsObject(dictionary[text], "\"" + text + "\"");
			CheckKeys(allowed: (text == "R1") ? new string[2] { "enabled", "properties" } : ((!(text == "R5")) ? new string[1] { "enabled" } : new string[2] { "enabled", "keywords" }), obj: obj, where: "\"" + text + "\"", requireAll: false);
			bool ruleEnabled = (dictionary2[text] = AsBool(Get(obj, "enabled", text), text + ".enabled"));
			if (text == "R1")
			{
				requiredProperties = ReadProperties(Get(obj, "properties", text), ruleEnabled);
			}
			else if (text == "R5")
			{
				toleranceKeywords = ReadStringList(Get(obj, "keywords", text), "R5.keywords", ruleEnabled);
			}
		}
		return new DrawCheckConfig(dictionary2, requiredProperties, toleranceKeywords);
	}

	private static List<RequiredProperty> ReadProperties(object value, bool ruleEnabled)
	{
		IList list = AsArray(value, "R1.properties");
		if (ruleEnabled && list.Count == 0)
		{
			throw new ConfigException("R1.properties is empty but R1 is enabled. List at least one property, or set \"enabled\": false.");
		}
		List<RequiredProperty> list2 = new List<RequiredProperty>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < list.Count; i++)
		{
			string text = "R1.properties[" + (i + 1) + "]";
			IDictionary<string, object> obj = AsObject(list[i], text);
			CheckKeys(obj, text, requireAll: false, new string[2] { "name", "source" });
			string text2 = AsString(Get(obj, "name", text), text + ".name").Trim();
			if (text2.Length == 0)
			{
				throw new ConfigException(text + ".name is empty.");
			}
			if (!hashSet.Add(text2))
			{
				throw new ConfigException("Property \"" + text2 + "\" is listed twice in R1.properties.");
			}
			string text3 = AsString(Get(obj, "source", text), text + ".source").Trim().ToLowerInvariant();
			list2.Add(new RequiredProperty(text2, text3 switch
			{
				"drawing" => PropertySource.Drawing, 
				"model" => PropertySource.Model, 
				"both" => PropertySource.Both, 
				_ => throw new ConfigException(text + ".source is \"" + text3 + "\". Allowed values: \"drawing\", \"model\", \"both\"."), 
			}));
		}
		return list2;
	}

	private static List<string> ReadStringList(object value, string where, bool ruleEnabled)
	{
		IList list = AsArray(value, where);
		List<string> list2 = new List<string>();
		for (int i = 0; i < list.Count; i++)
		{
			string text = AsString(list[i], where + "[" + (i + 1) + "]").Trim();
			if (text.Length == 0)
			{
				throw new ConfigException(where + "[" + (i + 1) + "] is empty.");
			}
			list2.Add(text);
		}
		if (ruleEnabled && list2.Count == 0)
		{
			throw new ConfigException(where + " is empty but the rule is enabled.");
		}
		return list2;
	}

	private static IDictionary<string, object> AsObject(object value, string where)
	{
		return (value as IDictionary<string, object>) ?? throw new ConfigException(Capitalize(where) + " must be a JSON object { ... }.");
	}

	private static IList AsArray(object value, string where)
	{
		if (value is string || !(value is IList))
		{
			throw new ConfigException(where + " must be a list [ ... ].");
		}
		return (IList)value;
	}

	private static string AsString(object value, string where)
	{
		return (value as string) ?? throw new ConfigException(where + " must be text in quotes.");
	}

	private static bool AsBool(object value, string where)
	{
		if (!(value is bool))
		{
			throw new ConfigException(where + " must be true or false.");
		}
		return (bool)value;
	}

	private static object Get(IDictionary<string, object> obj, string key, string where)
	{
		if (!obj.TryGetValue(key, out var value))
		{
			throw new ConfigException("Missing \"" + key + "\" in " + where + ".");
		}
		return value;
	}

	private static void CheckKeys(IDictionary<string, object> obj, string where, bool requireAll, string[] allowed)
	{
		foreach (string key in obj.Keys)
		{
			if (!allowed.Contains(key, StringComparer.Ordinal))
			{
				throw new ConfigException("Unknown key \"" + key + "\" in " + where + ". Allowed: " + string.Join(", ", allowed) + ".");
			}
		}
		if (!requireAll)
		{
			return;
		}
		foreach (string text in allowed)
		{
			if (!obj.ContainsKey(text))
			{
				throw new ConfigException("Missing \"" + text + "\" in " + where + ". All five rules R1 to R5 must be listed.");
			}
		}
	}

	private static string Capitalize(string s)
	{
		if (s.Length != 0)
		{
			return char.ToUpperInvariant(s[0]) + s.Substring(1);
		}
		return s;
	}
}
