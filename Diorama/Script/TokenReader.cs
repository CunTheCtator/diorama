using System.Collections.Generic;

namespace Diorama;

public sealed class TokenReader
{
    private readonly IReadOnlyList<Token> _tokens;
    private readonly string _fileName;

    private int _index;

    public Token Current => _tokens[_index];

    public TokenReader(IReadOnlyList<Token> tokens, string fileName)
    {
        _tokens = tokens;
        _fileName = fileName;
    }

    public Token Advance() => _tokens[_index++];

    public bool Is(TokenKind kind, string value) => Current.Kind == kind && Current.Value == value;

    public bool TryAdvance(TokenKind kind, string value)
    {
        if (!Is(kind, value))
            return false;

        _index++;
        return true;
    }

    public bool TryAdvancePastLines(TokenKind kind, string value)
    {
        int start = _index;
        SkipEndOfLines();

        if (TryAdvance(kind, value))
            return true;

        _index = start;
        return false;
    }

    public void SkipEndOfLines()
    {
        while (Current.Kind == TokenKind.EndOfLine)
            _index++;
    }

    public void ExpectEndOfLine()
    {
        if (Current.Kind != TokenKind.EndOfLine)
            throw Unexpected();

        _index++;
    }

    public ScriptException Unexpected()
    {
        string description = Current.Kind switch
        {
            TokenKind.Command => $"'@{Current.Value}'",
            TokenKind.Keyword => $"'#{Current.Value}'",
            TokenKind.Variable => $"'${Current.Value}'",
            TokenKind.EndOfLine => "end of line",
            TokenKind.EndOfFile => "end of file",
            _ => $"'{Current.Value}'"
        };

        return Error($"Unexpected {description}.");
    }

    public ScriptException Error(string message) => new(_fileName, Current.Line, message);

    public ScriptException ErrorAt(int line, string message) => new(_fileName, line, message);
}
