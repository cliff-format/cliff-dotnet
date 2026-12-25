using System.Text.Json;
using System.Text.Json.Nodes;

namespace CliffFormat.Tests;

public sealed class Cliff12Tests
{
    private const string Sample = "CLIFF 1.2\nnamespace: demo\nclan: ui\nsource-language: en\ntarget-language: fr\n" +
                                  "[ui.shop]\n<ok>\nsource: \"}\"\nstatus: initial\n[ui]\ntype: label\n<ok>\nsource: \"\"\nstatus: initial\n";

    [Fact]
    public void Binds_late_parents_and_keeps_short_ids()
    {
        CliffDocument doc = Cliff.ParseTolerant(Sample);
        Assert.Equal("label", doc.Resolve(doc.Groups[0], doc.Groups[0].Entries[0]).Type);
        Assert.Empty(doc.InspectIdentity().Conflicts);
        Assert.Equal(2, Cliff.Parse(Cliff.Serialize(doc)).Groups.Count);
        Assert.Throws<CliffFormatException>(() => Cliff.Serialize(Cliff.Parse(Sample.Replace("[ui]", "[ui.shop]"))));
    }

    private static JsonNode Fixture(string name)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "conformance", name + ".json");
        return JsonNode.Parse(File.ReadAllBytes(path))!;
    }

    [Fact]
    public void Check_document_vectors()
    {
        var vectors = Fixture("cases");
        var failures = new List<string>();
        foreach (var node in vectors.AsArray())
        {
            string id = node!["id"]!.ToString();
            string expected = node["expected"]!.ToString();
            try
            {
                var doc = Cliff.Parse(node["document"]!.ToString());
                bool invalid = Cliff.Validate(doc).Any(i => i.Severity == CliffSeverity.Error);
                if (invalid != (expected != "accept"))
                {
                    failures.Add(id + " validity");
                }

                if (expected == "reject")
                {
                    continue;
                }

                var actual = new JsonObject();
                foreach (var g in doc.Groups)
                {
                    foreach (var e in g.Entries)
                    {
                        var r = doc.Resolve(g, e);
                        actual[$"[{g.Path}]<{e.Id}>"] = new JsonObject
                        {
                            ["format"] = r.Format,
                            ["type"] = r.Type,
                            ["context"] = r.Context,
                            ["emotion"] = JsonSerializer.SerializeToNode(r.Emotion),
                            ["max-width"] = r.MaxWidth,
                            ["source"] = e.Source,
                            ["target"] = e.Target,
                            ["status"] = e.Status
                        };
                    }
                }

                if (!JsonNode.DeepEquals(actual, node["resolved"] ?? node["resolvedBeforeMessageCheck"]))
                {
                    failures.Add(id + " resolution");
                }

                if (!invalid)
                {
                    string result = Cliff.Serialize(doc);
                    if (result != node["canonical"]!.ToString() || result != Cliff.Serialize(Cliff.Parse(result)))
                    {
                        failures.Add(id + " bytes");
                    }
                }
            }
            catch (CliffFormatException ex)
            {
                if (expected != "reject")
                {
                    failures.Add(id + " " + ex.Message);
                }
            }
        }
        Assert.Empty(failures);
    }

    [Fact]
    public void Check_identity_batches()
    {
        var vectors = Fixture("identity");
        foreach (var node in vectors.AsArray())
        {
            var doc = Cliff.Parse(node!["document"]!.ToString());
            bool complete = node["completeInput"]!.GetValue<bool>();
            var result = doc.InspectIdentity(complete);
            if (complete && result.Conflicts.Count > 0)
            {
                var ex = Assert.Throws<CliffFormatException>(() => Cliff.ParseTolerant(node["document"]!.ToString()));
                Assert.Equal(result.Conflicts.Select(c => c.Key), ex.Diagnostics.Where(c => c.Key != null).Select(c => c.Key));
            }
            var batches = new JsonArray();
            if (complete)
            {
                batches.Add(JsonSerializer.SerializeToNode(result.Conflicts.Select(i => new
                {
                    code = i.Code,
                    key = i.Key,
                    positions = i.Positions.Select(p => new { line = p.Line, column = p.Column, text = p.Text })
                })));
            }
            var actual = new JsonObject
            {
                ["occurrences"] = doc.Groups.Sum(g => g.Entries.Count),
                ["coverage"] = result.Complete ? "complete" : "incomplete",
                ["batches"] = batches
            };
            Assert.True(JsonNode.DeepEquals(actual, node["expected"]), node["id"]!.ToString());
        }
    }

    [Fact]
    public void Check_static_formats()
    {
        var fixture = Fixture("acceptance");
        foreach (var node in fixture["backend"]!.AsArray())
        {
            string text = Sample.Replace("source: \"}\"", "format: " + node!["format"] +
                "\nsource: " + CliffString.Quote(node["decoded"]!.ToString()));
            Assert.Equal(node["static"]!.ToString() == "invalid", Cliff.Validate(text).Any(i => i.Severity == CliffSeverity.Error));
        }
    }

    [Fact]
    public void Check_format_matrix()
    {
        var matrix = Fixture("inheritance");
        foreach (var row in matrix["rows"]!.AsArray())
        {
            string indices = row![0]!.ToString();
            string[] parts = ["CLIFF 1.2\nnamespace: a\nclan: b\nsource-language: en\ntarget-language: fr",
                "[ui]\ntype: label", "[ui.shop.dialog]", "<ask>\nsource: 'Hi'\nstatus: initial"];
            for (int i = 0; i < parts.Length; i++)
            {
                string form = matrix["forms"]![indices[i] - '0']!.ToString();
                if (form.Length > 0)
                {
                    parts[i] += "\nformat" + form;
                }
            }
            var doc = Cliff.Parse(string.Join("\n", parts));
            var group = doc.Groups[1];
            Assert.Equal(row[1]!.ToString(), doc.Resolve(group, group.Entries[0]).Format);
            var declarations = new[] { doc.Header.Operations, doc.Groups[0].Operations,
                group.Operations, group.Entries[0].Operations };
            int last = Array.FindLastIndex(declarations, ops => ops.ContainsKey("format"));
            Assert.Equal(row[2]!.ToString(), last < 0 ? "default" : matrix["levels"]![last]!.ToString());
            Assert.Equal(row[3]!.ToString(), last < 0 ? "default" : declarations[last]["format"]);
        }
    }

    [Fact]
    public void Checks_rendered_samples()
    {
        Assert.Equal(16, Cliff.CheckRenderedWidth(16, ["👩‍💻 🇨🇳 👍🏽 1️⃣ ♥︎ ♥️"]).Cells);
        Assert.Equal(2, Cliff.CheckRenderedWidth(2, ["A\r\n中"]).Cells);
        Assert.Equal(0, Cliff.CheckRenderedWidth(4, [""]).Cells);
        Assert.Equal("not-applicable", Cliff.CheckRenderedWidth(4, null).Status);
        Assert.Equal("incomplete", Cliff.CheckRenderedWidth(4, ["A\tB"], true).Status);
        Assert.Equal(("pass", (int?)5), Cliff.CheckRenderedWidth(5, ["A\tB"], true, 4));
        Assert.Equal("incomplete", Cliff.CheckRenderedWidth(4, ["Hi A"]).Status);
        Assert.Equal("fail", Cliff.CheckRenderedWidth(4, ["Hi A", "Hi Ada", null]).Status);
    }

    [Theory]
    [InlineData("1.0")]
    [InlineData("1.1")]
    public void Edits_native_versions(string version)
    {
        var text = Sample.Split("[ui]\n")[0].Replace("1.2", version)
            .Replace("source: \"}\"", "type: label\nsource: \"{name}\"\ntarget: \"{$name}\"")
            .Replace("initial", "translated");
        var doc = Cliff.Parse(text);
        var entry = doc.Groups[0].Entries[0];
        entry.Source = "Hi {name}";
        Assert.StartsWith("CLIFF " + version + "\n", Cliff.Serialize(doc));
        if (version == "1.0")
        {
            entry.Id = "SAVE_1";
        }
        else
        {
            doc.Groups.Add(new CliffGroup { Path = "ui.other", Entries = { entry } });
        }

        Assert.Throws<CliffFormatException>(() => Cliff.Serialize(doc));
    }

    [Fact]
    public void Canonicalizes_extended_values()
    {
        string input = Sample + "x-title: 'a'\n'b'\nx-list: [ 'x', 001, ]\n[other,]\n";
        Assert.Contains("x-list: [\"x\", 001, other]\nx-title: \"ab\"\n", Cliff.Serialize(Cliff.Parse(input)));
    }

    [Theory]
    [InlineData("mf1", "{n,choice,0#none|1#{x,foo}}", false)]
    [InlineData("mf1", "{n,choice,0#none|1#{x,NUMBER}}", true)]
    [InlineData("mf2", "{$x :number bad=}", false)]
    [InlineData("mf2", "{$x :number @a=one @a=two}", true)]
    public void Checks_nested_messages(string format, string pattern, bool valid)
    {
        var doc = Cliff.Parse(Sample);
        var entry = doc.Groups[0].Entries[0];
        entry.Source = pattern;
        entry.Format = format;
        Assert.Equal(valid, !Cliff.Validate(doc).Any(d => d.Severity == CliffSeverity.Error));
    }
}
