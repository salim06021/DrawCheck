using System;
using System.IO;
using DrawCheck.Core;
using Xunit;

namespace DrawCheck.Tests;

public class ConfigLoaderTests
{
    private const string Valid = @"{
      ""R1"": { ""enabled"": true, ""properties"": [
          { ""name"": ""Description"", ""source"": ""model"" },
          { ""name"": ""DrawnBy"",     ""source"": ""drawing"" },
          { ""name"": ""Revision"",    ""source"": ""both"" } ] },
      ""R2"": { ""enabled"": true },
      ""R3"": { ""enabled"": false },
      ""R4"": { ""enabled"": true },
      ""R5"": { ""enabled"": true, ""keywords"": [ ""ISO 2768"", ""  GENERAL TOLERANCES  "" ] }
    }";

    private static string Message(string json) => Assert.Throws<ConfigException>(() => ConfigLoader.Parse(json)).Message;

    [Fact]
    public void Parses_a_valid_file()
    {
        DrawCheckConfig c = ConfigLoader.Parse(Valid);

        Assert.True(c.IsEnabled("R1"));
        Assert.False(c.IsEnabled("R3"));
        Assert.Equal(3, c.RequiredProperties.Count);
        Assert.Equal("Description", c.RequiredProperties[0].Name);
        Assert.Equal(PropertySource.Model, c.RequiredProperties[0].Source);
        Assert.Equal(PropertySource.Drawing, c.RequiredProperties[1].Source);
        Assert.Equal(PropertySource.Both, c.RequiredProperties[2].Source);
        Assert.Equal(new[] { "ISO 2768", "GENERAL TOLERANCES" }, c.ToleranceKeywords);
    }

    [Fact]
    public void Unknown_rule_id_is_not_enabled()
    {
        Assert.False(ConfigLoader.Parse(Valid).IsEnabled("R6"));
    }

    [Fact]
    public void Shipped_configuration_is_valid()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConfigLoader.FileName);
        DrawCheckConfig c = ConfigLoader.Load(path);

        foreach (string id in DrawCheckConfig.RuleIds)
        {
            Assert.True(c.IsEnabled(id), id);
        }
        Assert.Equal(5, c.RequiredProperties.Count);
        Assert.Contains("ISO 2768", c.ToleranceKeywords);
    }

    [Fact]
    public void Source_is_case_insensitive_and_trimmed()
    {
        DrawCheckConfig c = ConfigLoader.Parse(Valid.Replace(@"""source"": ""model""", @"""source"": "" Model """));
        Assert.Equal(PropertySource.Model, c.RequiredProperties[0].Source);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("{ \"R1\": }")]
    public void Invalid_json_is_refused(string json)
    {
        Assert.StartsWith("The file is not valid JSON", Message(json));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("")]
    public void Root_must_be_an_object(string json)
    {
        Assert.Equal("The file must be a JSON object { ... }.", Message(json));
    }

    [Fact]
    public void Unknown_top_level_key_is_refused()
    {
        string json = Valid.Replace("\"R2\": { \"enabled\": true },", "\"R2\": { \"enabled\": true }, \"R6\": { \"enabled\": true },");
        Assert.Equal("Unknown key \"R6\" in the file. Allowed: R1, R2, R3, R4, R5.", Message(json));
    }

    [Fact]
    public void Every_rule_must_be_listed()
    {
        string json = Valid.Replace("\"R3\": { \"enabled\": false },", "");
        Assert.Equal("Missing \"R3\" in the file. All five rules R1 to R5 must be listed.", Message(json));
    }

    [Fact]
    public void Misspelled_key_cannot_switch_a_rule_off_silently()
    {
        string json = Valid.Replace("\"R2\": { \"enabled\": true }", "\"R2\": { \"enabeld\": false }");
        Assert.Equal("Unknown key \"enabeld\" in \"R2\". Allowed: enabled.", Message(json));
    }

    [Fact]
    public void Missing_enabled_is_refused()
    {
        string json = Valid.Replace("\"R4\": { \"enabled\": true }", "\"R4\": { }");
        Assert.Equal("Missing \"enabled\" in R4.", Message(json));
    }

    [Theory]
    [InlineData("\"true\"")]
    [InlineData("1")]
    [InlineData("null")]
    public void Enabled_must_be_a_boolean(string value)
    {
        string json = Valid.Replace("\"R2\": { \"enabled\": true }", "\"R2\": { \"enabled\": " + value + " }");
        Assert.Equal("R2.enabled must be true or false.", Message(json));
    }

    [Fact]
    public void Rule_must_be_an_object()
    {
        string json = Valid.Replace("\"R2\": { \"enabled\": true }", "\"R2\": true");
        Assert.Equal("\"R2\" must be a JSON object { ... }.", Message(json));
    }

    [Fact]
    public void Keywords_key_is_only_allowed_in_R5()
    {
        string json = Valid.Replace("\"R2\": { \"enabled\": true }", "\"R2\": { \"enabled\": true, \"keywords\": [] }");
        Assert.Equal("Unknown key \"keywords\" in \"R2\". Allowed: enabled.", Message(json));
    }

    [Fact]
    public void Empty_property_list_is_refused_when_R1_is_enabled()
    {
        string json = "{ \"R1\": { \"enabled\": true, \"properties\": [] }, \"R2\": { \"enabled\": true }, \"R3\": { \"enabled\": true }, \"R4\": { \"enabled\": true }, \"R5\": { \"enabled\": false, \"keywords\": [] } }";
        Assert.Equal("R1.properties is empty but R1 is enabled. List at least one property, or set \"enabled\": false.", Message(json));
    }

    [Fact]
    public void Empty_lists_are_allowed_when_the_rule_is_disabled()
    {
        string json = "{ \"R1\": { \"enabled\": false, \"properties\": [] }, \"R2\": { \"enabled\": true }, \"R3\": { \"enabled\": true }, \"R4\": { \"enabled\": true }, \"R5\": { \"enabled\": false, \"keywords\": [] } }";
        DrawCheckConfig c = ConfigLoader.Parse(json);
        Assert.Empty(c.RequiredProperties);
        Assert.Empty(c.ToleranceKeywords);
    }

    [Fact]
    public void Properties_must_be_a_list()
    {
        string json = Valid.Replace("\"properties\": [", "\"properties\": \"Description\", \"x\": [");
        Assert.Equal("Unknown key \"x\" in \"R1\". Allowed: enabled, properties.", Message(json));
        string json2 = "{ \"R1\": { \"enabled\": true, \"properties\": \"Description\" }, \"R2\": { \"enabled\": true }, \"R3\": { \"enabled\": true }, \"R4\": { \"enabled\": true }, \"R5\": { \"enabled\": true, \"keywords\": [\"ISO\"] } }";
        Assert.Equal("R1.properties must be a list [ ... ].", Message(json2));
    }

    [Fact]
    public void Duplicate_property_is_refused_ignoring_case()
    {
        string json = Valid.Replace("\"name\": \"DrawnBy\"", "\"name\": \"description\"");
        Assert.Equal("Property \"description\" is listed twice in R1.properties.", Message(json));
    }

    [Fact]
    public void Empty_property_name_is_refused()
    {
        string json = Valid.Replace("\"name\": \"DrawnBy\"", "\"name\": \"   \"");
        Assert.Equal("R1.properties[2].name is empty.", Message(json));
    }

    [Fact]
    public void Unknown_source_is_refused()
    {
        string json = Valid.Replace("\"source\": \"both\"", "\"source\": \"sheet\"");
        Assert.Equal("R1.properties[3].source is \"sheet\". Allowed values: \"drawing\", \"model\", \"both\".", Message(json));
    }

    [Fact]
    public void Property_needs_a_source()
    {
        string json = Valid.Replace("{ \"name\": \"DrawnBy\",     \"source\": \"drawing\" }", "{ \"name\": \"DrawnBy\" }");
        Assert.Equal("Missing \"source\" in R1.properties[2].", Message(json));
    }

    [Fact]
    public void Property_name_must_be_text()
    {
        string json = Valid.Replace("\"name\": \"DrawnBy\"", "\"name\": 12");
        Assert.Equal("R1.properties[2].name must be text in quotes.", Message(json));
    }

    [Fact]
    public void Empty_keyword_is_refused()
    {
        string json = Valid.Replace("\"ISO 2768\"", "\" \"");
        Assert.Equal("R5.keywords[1] is empty.", Message(json));
    }

    [Fact]
    public void Empty_keyword_list_is_refused_when_R5_is_enabled()
    {
        string json = Valid.Replace("[ \"ISO 2768\", \"  GENERAL TOLERANCES  \" ]", "[]");
        Assert.Equal("R5.keywords is empty but the rule is enabled.", Message(json));
    }

    [Fact]
    public void Load_reports_a_missing_file()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        ConfigException ex = Assert.Throws<ConfigException>(() => ConfigLoader.Load(path));
        Assert.Equal("Configuration file not found: " + path, ex.Message);
    }

    [Fact]
    public void Load_names_the_file_and_the_problem()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, "[]");
        try
        {
            ConfigException ex = Assert.Throws<ConfigException>(() => ConfigLoader.Load(path));
            Assert.Equal("Invalid configuration file " + path + ":" + Environment.NewLine + "The file must be a JSON object { ... }.", ex.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_reads_utf8_accents()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, Valid.Replace("ISO 2768", "TOLÉRANCES GÉNÉRALES"), new System.Text.UTF8Encoding(false));
        try
        {
            Assert.Equal("TOLÉRANCES GÉNÉRALES", ConfigLoader.Load(path).ToleranceKeywords[0]);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
