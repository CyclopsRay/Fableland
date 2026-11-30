namespace Fableland.MapCreation.Data;

using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>
/// MapObjects.gdd §4 `function` — y = f(x) from a small whitelisted set: numbers, <c>x</c>,
/// <c>pi</c>, <c>e</c>, <c>+ − * / ^</c>, parentheses, unary minus, and <c>sin cos abs sqrt
/// pow(a,b) min(a,b) max(a,b)</c>. Parsed once into a tree; nothing else can run. Pure C#.
/// </summary>
public sealed class ColliderExpression
{
    private readonly Func<double, double> _eval;

    private ColliderExpression(Func<double, double> eval) { _eval = eval; }

    public float Evaluate(float x) => (float)_eval(x);

    public static bool TryParse(string text, out ColliderExpression expression, out string error)
    {
        expression = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text)) { error = "empty expression"; return false; }
        try
        {
            var parser = new Parser(text);
            Func<double, double> f = parser.ParseExpression();
            parser.ExpectEnd();
            expression = new ColliderExpression(f);
            return true;
        }
        catch (FormatException e)
        {
            error = e.Message;
            return false;
        }
    }

    private sealed class Parser
    {
        private readonly string _s;
        private int _i;

        public Parser(string s) { _s = s; }

        public void ExpectEnd()
        {
            Skip();
            if (_i < _s.Length) throw new FormatException($"unexpected '{_s[_i]}' at {_i}");
        }

        public Func<double, double> ParseExpression()
        {
            Func<double, double> left = ParseTerm();
            while (true)
            {
                Skip();
                if (Eat('+')) { var l = left; var r = ParseTerm(); left = x => l(x) + r(x); }
                else if (Eat('-')) { var l = left; var r = ParseTerm(); left = x => l(x) - r(x); }
                else return left;
            }
        }

        private Func<double, double> ParseTerm()
        {
            Func<double, double> left = ParseUnary();
            while (true)
            {
                Skip();
                if (Eat('*')) { var l = left; var r = ParseUnary(); left = x => l(x) * r(x); }
                else if (Eat('/')) { var l = left; var r = ParseUnary(); left = x => l(x) / r(x); }
                else return left;
            }
        }

        private Func<double, double> ParseUnary()
        {
            Skip();
            if (Eat('-')) { var inner = ParseUnary(); return x => -inner(x); }
            if (Eat('+')) return ParseUnary();
            return ParsePower();
        }

        private Func<double, double> ParsePower()
        {
            Func<double, double> b = ParseAtom();
            Skip();
            if (Eat('^')) { var e = ParseUnary(); return x => Math.Pow(b(x), e(x)); }
            return b;
        }

        private Func<double, double> ParseAtom()
        {
            Skip();
            if (_i >= _s.Length) throw new FormatException("unexpected end");
            char c = _s[_i];
            if (Eat('('))
            {
                var inner = ParseExpression();
                Skip();
                if (!Eat(')')) throw new FormatException($"missing ')' at {_i}");
                return inner;
            }
            if (char.IsDigit(c) || c == '.')
            {
                int start = _i;
                while (_i < _s.Length && (char.IsDigit(_s[_i]) || _s[_i] == '.')) _i++;
                if (!double.TryParse(_s.AsSpan(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                    throw new FormatException($"bad number at {start}");
                return _ => v;
            }
            if (char.IsLetter(c))
            {
                int start = _i;
                while (_i < _s.Length && char.IsLetter(_s[_i])) _i++;
                string name = _s.Substring(start, _i - start).ToLowerInvariant();
                switch (name)
                {
                    case "x": return x => x;
                    case "pi": return _ => Math.PI;
                    case "e": return _ => Math.E;
                }
                List<Func<double, double>> args = Arguments();
                Func<double, double> a0 = args.Count > 0 ? args[0] : null, a1 = args.Count > 1 ? args[1] : null;
                (int want, Func<double, double> f) = name switch
                {
                    "sin" => (1, (Func<double, double>)(x => Math.Sin(a0(x)))),
                    "cos" => (1, x => Math.Cos(a0(x))),
                    "abs" => (1, x => Math.Abs(a0(x))),
                    "sqrt" => (1, x => Math.Sqrt(a0(x))),
                    "pow" => (2, x => Math.Pow(a0(x), a1(x))),
                    "min" => (2, x => Math.Min(a0(x), a1(x))),
                    "max" => (2, x => Math.Max(a0(x), a1(x))),
                    _ => throw new FormatException($"'{name}' is not allowed"),
                };
                if (args.Count != want) throw new FormatException($"{name} takes {want} argument(s)");
                return f;
            }
            throw new FormatException($"unexpected '{c}' at {_i}");
        }

        private List<Func<double, double>> Arguments()
        {
            Skip();
            if (!Eat('(')) throw new FormatException($"expected '(' at {_i}");
            var args = new List<Func<double, double>> { ParseExpression() };
            Skip();
            while (Eat(',')) { args.Add(ParseExpression()); Skip(); }
            if (!Eat(')')) throw new FormatException($"missing ')' at {_i}");
            return args;
        }

        private bool Eat(char c)
        {
            if (_i < _s.Length && _s[_i] == c) { _i++; return true; }
            return false;
        }

        private void Skip()
        {
            while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
        }
    }
}
