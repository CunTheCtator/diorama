using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Diorama;

public sealed class ExpressionParser
{
    private static readonly string[][] OperatorLevels =
    {
        new[] { "||" },
        new[] { "&&" },
        new[] { "==", "!=" },
        new[] { "<", ">", "<=", ">=" },
        new[] { "+", "-" },
        new[] { "*", "/", "%" }
    };

    private readonly TokenReader _reader;

    public ExpressionParser(TokenReader reader)
    {
        _reader = reader;
    }

    public ScriptExpression Parse() => ParseLevel(0);

    private ScriptExpression ParseLevel(int level)
    {
        if (level == OperatorLevels.Length)
            return ParseUnary();

        ScriptExpression left = ParseLevel(level + 1);

        while (_reader.Current.Kind == TokenKind.Operator && OperatorLevels[level].Contains(_reader.Current.Value))
        {
            string operation = _reader.Advance().Value;
            left = new BinaryExpression(operation, left, ParseLevel(level + 1));
        }

        return left;
    }

    private ScriptExpression ParseUnary()
    {
        if (_reader.Current is { Kind: TokenKind.Operator, Value: "!" or "-" or "+" })
            return new UnaryExpression(_reader.Advance().Value, ParseUnary());

        return ParseValue();
    }

    private ScriptExpression ParseValue()
    {
        if (_reader.TryAdvance(TokenKind.Operator, "("))
        {
            ScriptExpression inner = Parse();
            ExpectClosingParenthesis();
            return inner;
        }

        switch (_reader.Current.Kind)
        {
            case TokenKind.Number:
                return new LiteralExpression(double.Parse(_reader.Advance().Value, CultureInfo.InvariantCulture));
            case TokenKind.String:
                return new LiteralExpression(_reader.Advance().Value);
            case TokenKind.Word:
                return ParseName();
            case TokenKind.EndOfLine or TokenKind.OpenBrace or TokenKind.CloseBrace:
                throw _reader.Error("A value is missing here.");
            default:
                throw _reader.Unexpected();
        }
    }

    private ScriptExpression ParseName()
    {
        string name = _reader.Advance().Value;

        if (name is "true" or "false")
            return new LiteralExpression(name == "true");

        return _reader.TryAdvance(TokenKind.Operator, "(")
            ? ParseFunction(name)
            : new VariableExpression(name);
    }

    private ScriptExpression ParseFunction(string name)
    {
        var arguments = new List<ScriptExpression>();

        if (!_reader.Is(TokenKind.Operator, ")"))
        {
            do
            {
                arguments.Add(Parse());
            }
            while (_reader.TryAdvance(TokenKind.Operator, ","));
        }

        ExpectClosingParenthesis();

        if (!MathFunctions.Exists(name))
            return new PluginFunctionExpression(name, arguments);

        if (!MathFunctions.Exists(name, arguments.Count))
            throw _reader.Error($"'{name}' can't be used with {arguments.Count} value(s).");

        return new FunctionExpression(name, arguments);
    }

    private void ExpectClosingParenthesis()
    {
        if (!_reader.TryAdvance(TokenKind.Operator, ")"))
            throw _reader.Error("Missing ')'.");
    }
}
