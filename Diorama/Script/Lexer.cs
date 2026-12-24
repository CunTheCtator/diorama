using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Diorama;

public sealed class Lexer
{
    private const string VoiceKeyword = "#voice";

    private static readonly string[] Operators =
    {
        "==", "!=", "<=", ">=", "&&", "||", "+=", "-=", "*=", "/=", "%=", "++", "--",
        "=", "<", ">", "!", "+", "-", "*", "/", "%", "(", ")", ","
    };

    private readonly string _source;
    private readonly string _fileName;
    private readonly List<Token> _tokens = new();

    private int _position;
    private int _line;

    private Lexer(string source, string fileName, int firstLine)
    {
        _line = firstLine;
        _source = source.ReplaceLineEndings("\n");
        _fileName = fileName;
    }

    public static IReadOnlyList<Token> Tokenize(string source, string fileName, int firstLine = 1)
    {
        var lexer = new Lexer(source, fileName, firstLine);
        lexer.ReadAll();
        return lexer._tokens;
    }

    private char Current => Peek(0);
    private bool IsAtEnd => _position >= _source.Length;
    private bool IsAtLineStart => _tokens.Count == 0 || _tokens[^1].Kind == TokenKind.EndOfLine;
    private bool IsAtStatementStart =>
        IsAtLineStart || _tokens[^1].Kind is TokenKind.OpenBrace or TokenKind.CloseBrace;

    private char Peek(int offset)
    {
        int index = _position + offset;
        return index < _source.Length ? _source[index] : '\0';
    }

    private void ReadAll()
    {
        while (true)
        {
            SkipSpacesAndComments();

            if (IsAtEnd)
                break;

            if (Current == '\n')
                ReadEndOfLine();
            else if (IsAtStatementStart)
                ReadStatementStart();
            else
                ReadArgument();
        }

        if (!IsAtLineStart)
            AddEndOfLine();

        Add(TokenKind.EndOfFile, "", _position);
    }

    private void ReadEndOfLine()
    {
        if (!IsAtLineStart)
            AddEndOfLine();

        _position++;
        _line++;
    }

    private void ReadStatementStart()
    {
        if (IsAtLineStart && IsAtTextTag())
            ReadNarration();
        else if (Current is '@' or '{' or '}')
            ReadArgument();
        else if (Current == '$')
            ReadVariableLine();
        else if (!TryReadChoice() && !TryReadDialogue())
            ReadNarration();
    }

    private void ReadArgument()
    {
        int start = _position;

        switch (Current)
        {
            case '@':
                ReadPrefixedName(TokenKind.Command, "command");
                break;
            case '#':
                ReadPrefixedName(TokenKind.Keyword, "keyword");
                break;
            case '"':
                Add(TokenKind.String, ReadString(), start);
                break;
            case '{':
                _position++;
                Add(TokenKind.OpenBrace, "{", start);
                break;
            case '}':
                _position++;
                Add(TokenKind.CloseBrace, "}", start);
                break;
            default:
                string word = ReadWord();
                Add(IsNumber(word) ? TokenKind.Number : TokenKind.Word, word, start);
                break;
        }
    }

    private void ReadPrefixedName(TokenKind kind, string description)
    {
        int start = _position;
        char prefix = Current;
        _position++;
        string name = ReadWord();

        if (name.Length == 0)
            throw Error($"Expected a {description} name after '{prefix}'.");

        Add(kind, name, start);

        if (kind == TokenKind.Command && name == "if")
            ReadExpression();
        else if (kind == TokenKind.Command && name == "else")
            ReadElseCondition();
    }

    private void ReadElseCondition()
    {
        SkipSpacesAndComments();
        int start = _position;

        if (ReadWord() == "if")
        {
            Add(TokenKind.Word, "if", start);
            ReadExpression();
        }
        else
        {
            _position = start;
        }
    }

    private void ReadVariableLine()
    {
        int start = _position;
        _position++;
        string name = ReadIdentifier();

        if (name.Length == 0)
            throw Error("'$' must be directly followed by a variable name, like '$trust = 0'.");

        Add(TokenKind.Variable, name, start);
        ReadExpression();
    }

    private void ReadExpression()
    {
        while (true)
        {
            SkipSpacesAndComments();

            if (IsAtEnd || Current is '\n' or '{' or '}')
                return;

            int start = _position;

            if (Current == '"')
                Add(TokenKind.String, ReadString(), start);
            else if (char.IsAsciiDigit(Current))
                Add(TokenKind.Number, ReadNumber(), start);
            else if (IsIdentifierStart(Current))
                Add(TokenKind.Word, ReadIdentifier(), start);
            else
                ReadOperator();
        }
    }

    private void ReadOperator()
    {
        if (Current == '$')
            throw Error("'$' is only for setting a variable. Read it with just its name.");

        if (Current == '#' && _tokens.FindLast(token => token.Kind is TokenKind.String or TokenKind.EndOfLine) is { Kind: TokenKind.String })
            throw Error("Options like '#name' go before '@if'.");

        foreach (string operation in Operators)
        {
            if (string.CompareOrdinal(_source, _position, operation, 0, operation.Length) == 0)
            {
                _position += operation.Length;
                Add(TokenKind.Operator, operation, _position - operation.Length);
                return;
            }
        }

        throw Error($"Unexpected '{Current}'.");
    }

    private string ReadNumber()
    {
        int start = _position;

        while (char.IsAsciiDigit(Current) || (Current == '.' && char.IsAsciiDigit(Peek(1))))
            _position++;

        string number = _source[start.._position];

        if (!IsNumber(number) || IsIdentifierStart(Current))
            throw Error($"'{number}{(IsIdentifierStart(Current) ? ReadIdentifier() : "")}' isn't a number.");

        return number;
    }

    private string ReadIdentifier()
    {
        int start = _position;

        if (IsIdentifierStart(Current))
        {
            while (IsIdentifierStart(Current) || char.IsDigit(Current))
                _position++;
        }

        return _source[start.._position];
    }

    private static bool IsIdentifierStart(char character) => char.IsLetter(character) || character == '_';

    private bool TryReadChoice()
    {
        if (Current != '"' || !HasClosingQuote())
            return false;

        int start = _position;
        int startLine = _line;
        string text = ReadString();
        int end = _position;
        SkipSpacesAndComments();

        if (_line == startLine && (Current == '{' && !IsAtTextTag() || IsAtIf() || IsAtChoiceOption()))
        {
            _tokens.Add(new Token(TokenKind.String, text, startLine, start, end - start));
            return true;
        }

        _position = start;
        _line = startLine;
        return false;
    }

    private bool HasClosingQuote()
    {
        for (int offset = 1; Peek(offset) is not ('\0' or '\n'); offset++)
        {
            if (Peek(offset) == '\\')
                offset++;
            else if (Peek(offset) == '"')
                return true;
        }

        return false;
    }

    private bool IsAtTextTag() => Current == '{' && TextTagParser.IsTagAt(_source, _position);

    private bool IsAtVoice() => string.CompareOrdinal(_source, _position, VoiceKeyword, 0, VoiceKeyword.Length) == 0;

    private bool IsAtIf()
    {
        return Current == '@' && Peek(1) == 'i' && Peek(2) == 'f' && !IsIdentifierStart(Peek(3));
    }

    private bool IsAtChoiceOption()
    {
        if (Current != '#' || !IsIdentifierStart(Peek(1)))
            return false;

        int start = _position;

        try
        {
            while (!IsAtEnd && Current != '\n' && !IsAtComment())
            {
                if (Current == '{' && !IsAtTextTag() || IsAtIf())
                    return true;

                if (Current == '"' && HasClosingQuote())
                    ReadString();
                else
                    _position++;
            }

            return false;
        }
        finally
        {
            _position = start;
        }
    }

    private bool TryReadDialogue()
    {
        int start = _position;
        int startLine = _line;
        string speaker = ReadWord();
        SkipSpacesAndComments();
        int textStart = _position;

        if (speaker.Length > 0 && _line == startLine && Current == '"')
        {
            string text = ReadString();
            int textEnd = _position;
            SkipSpacesAndComments();

            if (IsAtEnd || _line > startLine || Current is '\n' or '}' || IsAtVoice())
            {
                _tokens.Add(new Token(TokenKind.Word, speaker, startLine, start, speaker.Length));
                _tokens.Add(new Token(TokenKind.String, text, startLine, textStart, textEnd - textStart));

                if (_line > startLine)
                    AddEndOfLine();

                return true;
            }
        }

        _position = start;
        _line = startLine;
        return false;
    }

    private void ReadNarration()
    {
        if (!IsAtLineStart)
            throw Error("Narration must be on its own line.");

        int start = _position;
        int startLine = _line;
        var text = new StringBuilder();

        while (!IsAtEnd && Current != '\n' && _line == startLine)
        {
            if (IsAtComment())
                SkipComment();
            else if (Current == '"')
                CopyQuotedText(text);
            else
                text.Append(_source[_position++]);
        }

        _tokens.Add(new Token(TokenKind.Narration, text.ToString().TrimEnd(), startLine, start, _position - start));

        if (_line > startLine)
            AddEndOfLine();
    }

    private void CopyQuotedText(StringBuilder text)
    {
        int lineEnd = _source.IndexOf('\n', _position);
        int searchLength = (lineEnd < 0 ? _source.Length : lineEnd) - _position - 1;
        int closingQuote = _source.IndexOf('"', _position + 1, searchLength);
        int end = closingQuote < 0 ? _position + 1 : closingQuote + 1;

        text.Append(_source, _position, end - _position);
        _position = end;
    }

    private string ReadString()
    {
        var text = new StringBuilder();
        _position++;

        while (Current != '"')
        {
            if (IsAtEnd || Current == '\n')
                throw Error("Missing closing quote.");

            if (Current == '\\' && Peek(1) is '"' or '\\')
                _position++;

            text.Append(_source[_position++]);
        }

        _position++;
        return text.ToString();
    }

    private string ReadWord()
    {
        int start = _position;

        while (!IsAtEnd && !char.IsWhiteSpace(Current) &&
               Current is not ('{' or '}' or '"' or '#') && !IsAtComment())
        {
            _position++;
        }

        return _source[start.._position];
    }

    private void SkipSpacesAndComments()
    {
        while (!IsAtEnd)
        {
            if (IsAtComment())
                SkipComment();
            else if (Current != '\n' && char.IsWhiteSpace(Current))
                _position++;
            else
                break;
        }
    }

    private bool IsAtComment() => Current == '/' && Peek(1) is '/' or '*';

    private void SkipComment()
    {
        if (Peek(1) == '/')
        {
            while (!IsAtEnd && Current != '\n')
                _position++;

            return;
        }

        int end = _source.IndexOf("*/", _position + 2, StringComparison.Ordinal);

        if (end < 0)
            throw Error("Missing '*/' to close the comment.");

        for (; _position < end + 2; _position++)
        {
            if (Current == '\n')
                _line++;
        }
    }

    private static bool IsNumber(string word)
    {
        return double.TryParse(word, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _);
    }

    private void AddEndOfLine() => Add(TokenKind.EndOfLine, "", _position);

    private void Add(TokenKind kind, string value, int start) => _tokens.Add(new Token(kind, value, _line, start, _position - start));

    private ScriptException Error(string message) => new(_fileName, _line, message);
}
