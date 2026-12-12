using System.Globalization;

namespace CliffFormat.I18n;

internal static class PluralRules
{
    private static readonly Dictionary<string, RuleSet?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();

    public static string Select(string locale, decimal value, bool ordinal)
    {
        RuleSet? rules = GetRules(locale, ordinal);
        if (rules is null)
        {
            return value == 1m ? "one" : "other";
        }

        var operands = new PluralOperands(value);
        foreach (PluralCategory category in rules.Categories)
        {
            if (category.Condition is null || category.Condition.Evaluate(operands))
            {
                return category.Name;
            }
        }

        return "other";
    }

    public static string Select(string locale, double value, bool ordinal)
    {
        return Select(locale, ToDecimal(value), ordinal);
    }

    private static decimal ToDecimal(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return 0m;
        }

        try
        {
            return (decimal)value;
        }
        catch (OverflowException)
        {
            return value > 0 ? decimal.MaxValue : decimal.MinValue;
        }
    }

    private static RuleSet? GetRules(string locale, bool ordinal)
    {
        string key = locale + "|" + (ordinal ? "o" : "c");
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out RuleSet? cached))
            {
                return cached;
            }

            RuleSet? rules = Load(locale, ordinal);
            Cache[key] = rules;
            return rules;
        }
    }

    private static RuleSet? Load(string locale, bool ordinal)
    {
        Dictionary<string, int> map = ordinal ? PluralRuleData.OrdinalLocale : PluralRuleData.CardinalLocale;
        if (map.Count == 0)
        {
            return null;
        }

        string? candidate = locale;
        while (!string.IsNullOrEmpty(candidate))
        {
            if (map.TryGetValue(candidate, out int id))
            {
                return Parse(PluralRuleData.Rules[id], ordinal);
            }

            int separator = candidate.LastIndexOfAny(['-', '_']);
            if (separator <= 0)
            {
                break;
            }

            candidate = candidate.Substring(0, separator);
        }

        return map.TryGetValue("en", out int english) ? Parse(PluralRuleData.Rules[english], ordinal) : null;
    }

    private static RuleSet Parse(string text, bool ordinal)
    {
        var categories = new List<PluralCategory>();
        foreach (string part in text.Split(';'))
        {
            string trimmed = part.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            int colon = trimmed.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            string name = trimmed.Substring(0, colon).Trim();
            string rule = trimmed.Substring(colon + 1).Trim();
            categories.Add(new PluralCategory(name, rule.Length == 0 ? null : RuleParser.Parse(rule)));
        }

        return new RuleSet(categories);
    }

    private sealed class RuleSet(List<PluralCategory> categories)
    {
        public IReadOnlyList<PluralCategory> Categories { get; } = categories;
    }

    private sealed class PluralCategory(string name, RuleNode? condition)
    {
        public string Name { get; } = name;

        public RuleNode? Condition { get; } = condition;
    }

    internal readonly struct PluralOperands
    {
        public PluralOperands(decimal value)
        {
            decimal absolute = Math.Abs(value);
            N = absolute;
            I = decimal.Truncate(absolute);
            int[] bits = decimal.GetBits(absolute);
            V = (bits[3] >> 16) & 0xFF;
            string text = absolute.ToString("F" + V.ToString(CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture);
            int dot = text.IndexOf('.');
            string fraction = dot >= 0 ? text.Substring(dot + 1) : string.Empty;
            string trimmed = fraction.TrimEnd('0');
            W = trimmed.Length;
            F = fraction.Length == 0 ? 0m : decimal.Parse(fraction, CultureInfo.InvariantCulture);
            T = trimmed.Length == 0 ? 0m : decimal.Parse(trimmed, CultureInfo.InvariantCulture);
            C = 0m;
            E = 0m;
        }

        public decimal N { get; }

        public decimal I { get; }

        public decimal V { get; }

        public decimal W { get; }

        public decimal F { get; }

        public decimal T { get; }

        public decimal C { get; }

        public decimal E { get; }

        public decimal Operand(char name)
        {
            return name switch
            {
                'n' => N,
                'i' => I,
                'v' => V,
                'w' => W,
                'f' => F,
                't' => T,
                'c' => C,
                'e' => E,
                _ => 0m
            };
        }
    }
}

internal abstract class RuleNode
{
    public abstract bool Evaluate(PluralRules.PluralOperands operands);
}

internal sealed class RuleAnd(RuleNode left, RuleNode right) : RuleNode
{
    public override bool Evaluate(PluralRules.PluralOperands operands)
    {
        return left.Evaluate(operands) && right.Evaluate(operands);
    }
}

internal sealed class RuleOr(RuleNode left, RuleNode right) : RuleNode
{
    public override bool Evaluate(PluralRules.PluralOperands operands)
    {
        return left.Evaluate(operands) || right.Evaluate(operands);
    }
}

internal sealed class RuleRelation(
    char operand,
    decimal modulus,
    bool negated,
    IReadOnlyList<(decimal Low, decimal High)> ranges) : RuleNode
{
    public override bool Evaluate(PluralRules.PluralOperands operands)
    {
        decimal value = operands.Operand(operand);
        if (modulus != 0m)
        {
            value %= modulus;
        }

        bool matches = false;
        foreach ((decimal low, decimal high) in ranges)
        {
            if (value >= low && value <= high)
            {
                matches = true;
                break;
            }
        }

        return negated ? !matches : matches;
    }
}

internal sealed class RuleParser
{
    private readonly List<Token> _tokens;
    private int _index;

    private RuleParser(string text)
    {
        _tokens = Tokenize(text);
    }

    public static RuleNode Parse(string text)
    {
        var parser = new RuleParser(text);
        RuleNode node = parser.ParseCondition();
        return node;
    }

    private RuleNode ParseCondition()
    {
        RuleNode node = ParseAnd();
        while (Match(TokenKind.Or))
        {
            node = new RuleOr(node, ParseAnd());
        }

        return node;
    }

    private RuleNode ParseAnd()
    {
        RuleNode node = ParseRelation();
        while (Match(TokenKind.And))
        {
            node = new RuleAnd(node, ParseRelation());
        }

        return node;
    }

    private RuleNode ParseRelation()
    {
        Token operand = Next();
        if (operand.Kind != TokenKind.Operand)
        {
            throw new IcuFormatException("Expected a plural operand.");
        }

        decimal modulus = 0m;
        if (Peek(TokenKind.Mod) || Peek(TokenKind.Percent))
        {
            Next();
            Token mod = Next();
            if (mod.Kind != TokenKind.Number)
            {
                throw new IcuFormatException("Expected a modulus value.");
            }

            modulus = decimal.Parse(mod.Text, CultureInfo.InvariantCulture);
        }

        bool negated = false;
        if (Match(TokenKind.Not))
        {
            negated = true;
            if (!Match(TokenKind.Within) && !Match(TokenKind.In))
            {
                throw new IcuFormatException("Expected 'in' or 'within' after 'not'.");
            }
        }
        else if (!Match(TokenKind.Within) && !Match(TokenKind.In))
        {
            if (!Match(TokenKind.Equals))
            {
                if (Match(TokenKind.NotEquals))
                {
                    negated = true;
                }
                else
                {
                    throw new IcuFormatException("Expected a plural relation operator.");
                }
            }
        }

        List<(decimal Low, decimal High)> ranges = ParseRanges();
        return new RuleRelation(operand.Text[0], modulus, negated, ranges);
    }

    private List<(decimal Low, decimal High)> ParseRanges()
    {
        var ranges = new List<(decimal Low, decimal High)>();
        while (true)
        {
            Token low = Next();
            if (low.Kind != TokenKind.Number)
            {
                throw new IcuFormatException("Expected a number in a plural range.");
            }

            decimal min = decimal.Parse(low.Text, CultureInfo.InvariantCulture);
            decimal max = min;
            if (Match(TokenKind.Range))
            {
                Token high = Next();
                if (high.Kind != TokenKind.Number)
                {
                    throw new IcuFormatException("Expected a number after '..'.");
                }

                max = decimal.Parse(high.Text, CultureInfo.InvariantCulture);
            }

            ranges.Add((min, max));
            if (!Match(TokenKind.Comma))
            {
                break;
            }
        }

        return ranges;
    }

    private Token Next()
    {
        Token token = _tokens[_index];
        if (token.Kind != TokenKind.End)
        {
            _index++;
        }

        return token;
    }

    private bool Peek(TokenKind kind)
    {
        return _tokens[_index].Kind == kind;
    }

    private bool Match(TokenKind kind)
    {
        if (_tokens[_index].Kind != kind)
        {
            return false;
        }

        _index++;
        return true;
    }

    private static List<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        int index = 0;
        while (index < text.Length)
        {
            char current = text[index];
            if (char.IsWhiteSpace(current))
            {
                index++;
                continue;
            }

            if (current == ',')
            {
                tokens.Add(new Token(TokenKind.Comma, ","));
                index++;
                continue;
            }

            if (current == '%')
            {
                tokens.Add(new Token(TokenKind.Percent, "%"));
                index++;
                continue;
            }

            if (current == '.' && index + 1 < text.Length && text[index + 1] == '.')
            {
                tokens.Add(new Token(TokenKind.Range, ".."));
                index += 2;
                continue;
            }

            if (current == '=')
            {
                tokens.Add(new Token(TokenKind.Equals, "="));
                index++;
                continue;
            }

            if (current == '!' && index + 1 < text.Length && text[index + 1] == '=')
            {
                tokens.Add(new Token(TokenKind.NotEquals, "!="));
                index += 2;
                continue;
            }

            if (char.IsDigit(current))
            {
                int start = index;
                while (index < text.Length && char.IsDigit(text[index]))
                {
                    index++;
                }

                tokens.Add(new Token(TokenKind.Number, text.Substring(start, index - start)));
                continue;
            }

            if (char.IsLetter(current))
            {
                int start = index;
                while (index < text.Length && char.IsLetter(text[index]))
                {
                    index++;
                }

                string word = text.Substring(start, index - start);
                switch (word)
                {
                    case "and":
                        tokens.Add(new Token(TokenKind.And, word));
                        break;
                    case "or":
                        tokens.Add(new Token(TokenKind.Or, word));
                        break;
                    case "in":
                        tokens.Add(new Token(TokenKind.In, word));
                        break;
                    case "not":
                        tokens.Add(new Token(TokenKind.Not, word));
                        break;
                    case "within":
                        tokens.Add(new Token(TokenKind.Within, word));
                        break;
                    case "mod":
                        tokens.Add(new Token(TokenKind.Mod, word));
                        break;
                    case "n":
                    case "i":
                    case "v":
                    case "w":
                    case "f":
                    case "t":
                    case "c":
                    case "e":
                        tokens.Add(new Token(TokenKind.Operand, word));
                        break;
                    default:
                        throw new IcuFormatException($"Unknown plural rule token '{word}'.");
                }

                continue;
            }

            throw new IcuFormatException($"Unexpected character '{current}' in a plural rule.");
        }

        tokens.Add(new Token(TokenKind.End, string.Empty));
        return tokens;
    }

    private readonly struct Token(TokenKind kind, string text)
    {
        public TokenKind Kind { get; } = kind;

        public string Text { get; } = text;
    }

    private enum TokenKind
    {
        End,
        Operand,
        Number,
        Equals,
        NotEquals,
        In,
        Not,
        Within,
        And,
        Or,
        Mod,
        Percent,
        Range,
        Comma
    }
}
