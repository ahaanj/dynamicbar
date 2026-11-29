using System.Globalization;

namespace DynamicBar.Core;

internal static class Calculator
{
    public static string Evaluate(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) throw new FormatException("Enter an expression.");
        if (source.Length > 1024) throw new FormatException("Use 1,024 characters or fewer.");
        try { return new Parser(source).Read().ToString("0.############################", CultureInfo.InvariantCulture); }
        catch (OverflowException) { throw new FormatException("The number is too large."); }
        catch (DivideByZeroException) { throw new FormatException("Cannot divide by zero."); }
    }

    private sealed class Parser(string text)
    {
        private int at;
        private char Peek()
        {
            while (at < text.Length && char.IsWhiteSpace(text[at])) at++;
            return at < text.Length ? text[at] : '\0';
        }
        public decimal Read()
        {
            var result = Sum(0);
            Peek();
            if (at != text.Length) throw Error("Unexpected character");
            return result;
        }
        private FormatException Error(string message) => new($"{message} at position {at + 1}.");
        private decimal Sum(int depth)
        {
            var value = Product(depth);
            while (Peek() is '+' or '-' or '−')
            {
                var op = text[at++]; var rhs = Product(depth);
                value = op == '+' ? value + rhs : value - rhs;
            }
            return value;
        }
        private decimal Product(int depth)
        {
            var value = Atom(depth);
            while (Peek() is '*' or '/' or '×' or '÷')
            {
                var op = text[at++]; var rhs = Atom(depth);
                value = op is '*' or '×' ? value * rhs : value / rhs;
            }
            return value;
        }
        private decimal Atom(int depth)
        {
            if (depth > 64) throw Error("Expression is nested too deeply");
            var c = Peek();
            if (c is '+' or '-' or '−') { at++; var n = Atom(depth + 1); return c == '+' ? n : -n; }
            if (c == '(')
            {
                at++; var value = Sum(depth + 1);
                if (Peek() != ')') throw Error("Expected a closing parenthesis");
                at++; return value;
            }
            var first = at;
            while (at < text.Length && char.IsAsciiDigit(text[at])) at++;
            if (at < text.Length && text[at] == '.')
            {
                at++;
                while (at < text.Length && char.IsAsciiDigit(text[at])) at++;
            }
            if (first == at || at - first == 1 && text[first] == '.') throw Error("Expected a number");
            return decimal.Parse(text.AsSpan(first, at - first), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }
    }
}
