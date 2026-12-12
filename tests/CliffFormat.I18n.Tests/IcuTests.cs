namespace CliffFormat.I18n.Tests;

public sealed class IcuTests
{
    [Theory]
    [InlineData(1, "1 item")]
    [InlineData(2, "2 items")]
    public void FormatsMessageFormat1Plural(int count, string expected)
    {
        var parameters = new Dictionary<string, object?> { ["count"] = count };
        Assert.Equal(expected, IcuMessageFormat.Format("{count, plural, one {# item} other {# items}}", parameters, "en-US"));
    }

    [Theory]
    [InlineData(1, "one")]
    [InlineData(2, "few")]
    [InlineData(5, "many")]
    public void UsesCldrPluralRules(int count, string category)
    {
        var parameters = new Dictionary<string, object?> { ["count"] = count };
        Assert.Equal(category, IcuMessageFormat.Format("{count, plural, one {one} few {few} many {many} other {other}}", parameters, "ru-RU"));
    }

    [Fact]
    public void FormatsSelectAndNumber()
    {
        var parameters = new Dictionary<string, object?>
        {
            ["gender"] = "female",
            ["n"] = 1234.5m,
        };
        Assert.Equal("She", IcuMessageFormat.Format("{gender, select, female {She} male {He} other {They}}", parameters, "en-US"));
        Assert.Equal("1,234.5", IcuMessageFormat.Format("{n, number}", parameters, "en-US"));
    }

    [Fact]
    public void FormatsMessageFormat2SimpleAndMatch()
    {
        var parameters = new Dictionary<string, object?>
        {
            ["name"] = "Alice",
            ["count"] = 2,
        };
        Assert.Equal("Hello Alice", IcuMessageFormat.Format("Hello {$name}", parameters, "en-US"));

        const string message = ".input {$count :number}\n.match $count\none {{one item}}\n* {{many items}}";
        Assert.Equal("many items", IcuMessageFormat.Format(message, parameters, "en-US"));
    }

    [Fact]
    public void ReturnsParts()
    {
        var parameters = new Dictionary<string, object?> { ["name"] = "Alice" };
        IReadOnlyList<MessagePart> parts = IcuMessageFormat.FormatToParts("Hello {$name}!", parameters, "en-US");

        Assert.Equal(3, parts.Count);
        Assert.Equal(MessagePartKind.Literal, parts[0].Kind);
        Assert.Equal("Hello ", parts[0].Value);
        Assert.Equal(MessagePartKind.Expression, parts[1].Kind);
        Assert.Equal("Alice", parts[1].Value);
        Assert.Equal("Hello Alice!", string.Concat(parts.Select(part => part.Value)));
    }

    [Fact]
    public void DetectsDialects()
    {
        Assert.Equal(IcuDialect.Plain, IcuMessageFormat.DetectDialect("plain text"));
        Assert.Equal(IcuDialect.MessageFormat1, IcuMessageFormat.DetectDialect("{n, plural, other {x}}"));
        Assert.Equal(IcuDialect.MessageFormat2, IcuMessageFormat.DetectDialect("{$name}"));
    }
    [Fact]
    public void HandlesNestedSelectAndPlural()
    {
        var parameters = new Dictionary<string, object?>
        {
            ["gender"] = "female",
            ["count"] = 2,
        };
        const string message = "{gender, select, female {{count, plural, one {She has # item} other {She has # items}}} other {They}}";
        Assert.Equal("She has 2 items", IcuMessageFormat.Format(message, parameters, "en-US"));
    }

    [Fact]
    public void HandlesApostropheQuoting()
    {
        var parameters = new Dictionary<string, object?> { ["name"] = "Ada" };
        Assert.Equal("It's {name}", IcuMessageFormat.Format("It''s '{name}'", parameters, "en-US"));
    }

    [Fact]
    public void FormatsDatesAndOrdinals()
    {
        var parameters = new Dictionary<string, object?>
        {
            ["date"] = new DateTime(2026, 12, 12),
            ["place"] = 2,
        };
        Assert.Contains("2026", IcuMessageFormat.Format("{date, date, short}", parameters, "en-US"));
        Assert.Equal("2nd", IcuMessageFormat.Format("{place, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}", parameters, "en-US"));
    }

    [Fact]
    public void MatchesExactMessageFormat2KeysAndMarkup()
    {
        const string message = ".input {$count :number}\n.match $count\n1 {{exactly one}}\n* {{many}}";
        Assert.Equal("exactly one", IcuMessageFormat.Format(message, new Dictionary<string, object?> { ["count"] = 1 }, "en-US"));

        IReadOnlyList<MessagePart> parts = IcuMessageFormat.FormatToParts(
            "Hello {#b}{$name}{/b}",
            new Dictionary<string, object?> { ["name"] = "Ada" },
            "en-US");
        Assert.Contains(parts, part => part.Kind == MessagePartKind.Markup && part.Name == "b");
        Assert.Equal("Hello Ada", string.Concat(parts.Select(part => part.Value)));
    }

    [Fact]
    public void DetectsBracePlaceholdersAsMessageFormat1()
    {
        Assert.Equal(IcuDialect.MessageFormat1, IcuMessageFormat.DetectDialect("Hello {name}"));
        Assert.Equal(IcuDialect.MessageFormat2, IcuMessageFormat.DetectDialect("Hello {$name}"));
    }
    [Fact]
    public void FormatsMessageFormat2NumbersOptionsAndFunctions()
    {
        var parameters = new Dictionary<string, object?>
        {
            ["n"] = 1.5m,
            ["p"] = 0.25m,
            ["amount"] = 1250m,
            ["distance"] = 5m,
            ["offset"] = 2m,
        };

        Assert.Equal("1.50", IcuMessageFormat.Format("{$n :number minimumFractionDigits=2}", parameters, "en-US"));
        Assert.Equal("25%", IcuMessageFormat.Format("{$p :percent}", parameters, "en-US"));
        Assert.Contains("12.50", IcuMessageFormat.Format("{$amount :currency currency=EUR}", parameters, "en-US"));
        Assert.Equal("5 km", IcuMessageFormat.Format("{$distance :unit unit=kilometer}", parameters, "en-US"));
        Assert.Equal("3", IcuMessageFormat.Format("{$offset :offset add=1}", parameters, "en-US"));
    }

    [Fact]
    public void FormatsMessageFormat2DatesAndAttributes()
    {
        var parameters = new Dictionary<string, object?>
        {
            ["d"] = new DateTime(2026, 12, 12),
            ["n"] = 7,
        };

        Assert.Contains("December", IcuMessageFormat.Format("{$d :date month=long day=numeric year=numeric}", parameters, "en-US"));
        Assert.Contains("2026", IcuMessageFormat.Format("{$d :datetime dateStyle=short timeStyle=short}", parameters, "en-US"));
        Assert.Equal("7", IcuMessageFormat.Format("{$n :number @translate=no}", parameters, "en-US"));
    }

    [Fact]
    public void SupportsCustomFunctionsAndBidiIsolation()
    {
        var options = IcuFormatOptions.ForLocale("en-US");
        options.Functions.Register("upper", static (value, _, _) => (Convert.ToString(value) ?? string.Empty).ToUpperInvariant());
        options.BidiIsolation = true;

        var parameters = new Dictionary<string, object?> { ["name"] = "ada" };
        string result = IcuMessageFormat.Format("Hello {$name :upper}", parameters, options);

        Assert.Contains("ADA", result);
        Assert.Contains("\u2068", result);
        Assert.Contains("\u2069", result);
    }

    [Fact]
    public void SelectsTheMostSpecificMessageFormat2Variant()
    {
        const string message = ".input {$count :number}\n.match $count\n* {{many}}\none {{one}}";
        Assert.Equal("one", IcuMessageFormat.Format(message, new Dictionary<string, object?> { ["count"] = 1 }, "en-US"));

        const string multiline = ".input {$count :number}\n.match $count\none {{one item}}\n* {{\n  many items\n}}";
        Assert.Equal("many items", IcuMessageFormat.Format(multiline, new Dictionary<string, object?> { ["count"] = 2 }, "en-US"));
    }
    [Fact]
    public void FormatsMessageFormat1Skeletons()
    {
        var parameters = new Dictionary<string, object?>
        {
            ["n"] = 1234.5m,
            ["p"] = 0.25m,
            ["amount"] = 12.5m,
            ["d"] = new DateTime(2026, 12, 12),
        };

        Assert.Equal("1,234.5", IcuMessageFormat.Format("{n, number, ::.#}", parameters, "en-US"));
        Assert.Equal("25%", IcuMessageFormat.Format("{p, number, ::percent}", parameters, "en-US"));
        Assert.Contains("12.50", IcuMessageFormat.Format("{amount, number, ::currency/EUR}", parameters, "en-US"));
        Assert.Contains("2026", IcuMessageFormat.Format("{d, date, ::yMMMd}", parameters, "en-US"));
    }
}
