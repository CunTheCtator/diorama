using System.Collections.Generic;

namespace Diorama;

public sealed class Parser
{
    private const char ThoughtMarker = '*';

    private readonly TokenReader _reader;
    private readonly ExpressionParser _expressions;
    private readonly string _fileName;

    private string _labelName;
    private int _statementCount;
    private int _closingLine;

    private Parser(string source, string fileName, int firstLine)
    {
        _reader = new TokenReader(Lexer.Tokenize(source, fileName, firstLine), fileName);
        _expressions = new ExpressionParser(_reader);
        _fileName = fileName;
    }

    public static IReadOnlyList<Label> Parse(string source, string fileName, int firstLine = 1)
    {
        return new Parser(source, fileName, firstLine).ParseFile();
    }

    private IReadOnlyList<Label> ParseFile()
    {
        var labels = new List<Label>();
        _reader.SkipEndOfLines();

        while (_reader.Current.Kind != TokenKind.EndOfFile)
        {
            if (!_reader.Is(TokenKind.Command, "label"))
                throw _reader.Error("Expected '@label'. Everything in a script must be inside a label.");

            labels.Add(ParseLabel());
            _reader.ExpectEndOfLine();
            _reader.SkipEndOfLines();
        }

        return labels;
    }

    private Label ParseLabel()
    {
        int line = _reader.Advance().Line;

        if (_reader.Current.Kind is not (TokenKind.Word or TokenKind.Number))
            throw _reader.Error("Expected a name after '@label'.");

        _labelName = _reader.Advance().Value;
        _statementCount = 0;

        return new Label(_labelName, _fileName, line, ParseBlock(line, $"Label '{_labelName}'", out _));
    }

    private IReadOnlyList<Statement> ParseBlock(int ownerLine, string owner, out int endLine)
    {
        OpenBlock(owner);
        var statements = new List<Statement>();

        while (!TryCloseBlock(ownerLine, owner))
        {
            statements.Add(ParseStatement());
            EndLineInsideBlock();
        }

        endLine = _closingLine;
        return statements;
    }

    private void OpenBlock(string owner)
    {
        if (!_reader.TryAdvancePastLines(TokenKind.OpenBrace, "{"))
        {
            _reader.SkipEndOfLines();
            throw _reader.Error($"{owner} needs a '{{' here.");
        }

        _reader.SkipEndOfLines();
    }

    private bool TryCloseBlock(int ownerLine, string owner)
    {
        if (_reader.Current.Kind == TokenKind.EndOfFile)
            throw _reader.ErrorAt(ownerLine, $"{owner} is missing its closing '}}'.");

        _closingLine = _reader.Current.Line;
        return _reader.TryAdvance(TokenKind.CloseBrace, "}");
    }

    private void EndLineInsideBlock()
    {
        if (_reader.Current.Kind != TokenKind.CloseBrace)
            _reader.ExpectEndOfLine();

        _reader.SkipEndOfLines();
    }

    private Statement ParseStatement()
    {
        Token token = _reader.Current;

        return token.Kind switch
        {
            TokenKind.Command => ParseCommand(),
            TokenKind.Variable => ParseAssignment(),
            TokenKind.Word => ParseDialogue(),
            TokenKind.Narration => new NarrationStatement(NextId(), token.Line, _reader.Advance().Value),
            TokenKind.String => throw _reader.Error("Choices only work directly inside '@menu'."),
            _ => throw _reader.Unexpected()
        };
    }

    private DialogueStatement ParseDialogue()
    {
        Token speaker = _reader.Advance();

        if (_reader.Current.Kind != TokenKind.String)
            throw _reader.Unexpected();

        string text = _reader.Advance().Value;
        bool isThought = text.StartsWith(ThoughtMarker);

        return new DialogueStatement(
            NextId(),
            speaker.Line,
            speaker.Value,
            isThought ? text[1..] : text,
            isThought
        )
        {
            Voice = ParseVoice()
        };
    }

    private string ParseVoice()
    {
        if (!_reader.TryAdvance(TokenKind.Keyword, "voice"))
            return null;

        IReadOnlyList<string> values = ParseValues();

        return values.Count == 1
            ? values[0]
            : throw _reader.Error("'#voice' needs the name of one voice file, like '#voice taavi_012'.");
    }

    private AssignmentStatement ParseAssignment()
    {
        Token variable = _reader.Advance();

        if (variable.Value is "true" or "false")
            throw _reader.Error($"'{variable.Value}' can't be used as a variable name.");

        LineId id = NextId();
        Token operation = _reader.Current;

        if (operation is not { Kind: TokenKind.Operator, Value: "=" or "+=" or "-=" or "*=" or "/=" or "%=" or "++" or "--" })
            throw _reader.Error($"Expected '=' after '${variable.Value}'.");

        _reader.Advance();

        ScriptExpression value = operation.Value switch
        {
            "=" => _expressions.Parse(),
            "++" or "--" => Combine(variable, operation, new LiteralExpression(1.0)),
            _ => Combine(variable, operation, _expressions.Parse())
        };

        return new AssignmentStatement(id, variable.Line, variable.Value, value);
    }

    private static BinaryExpression Combine(Token variable, Token operation, ScriptExpression right)
    {
        return new BinaryExpression(operation.Value[..1], new VariableExpression(variable.Value), right);
    }

    private Statement ParseCommand()
    {
        switch (_reader.Current.Value)
        {
            case "label":
                throw _reader.Error($"A label can't be inside another label. Is '{_labelName}' missing its closing '}}'?");
            case "else":
                throw _reader.Error("'@else' needs an '@if' before it.");
            case "if":
                return ParseIf();
            case "menu":
                return ParseMenu();
            default:
                return ParseSimpleCommand();
        }
    }

    private IfStatement ParseIf()
    {
        LineId id = NextId();
        int line = _reader.Advance().Line;
        var branches = new List<IfBranch> { ParseIfBranch(_expressions.Parse(), line, "'@if'") };

        while (_reader.TryAdvancePastLines(TokenKind.Command, "else"))
        {
            int elseLine = _reader.Current.Line;

            if (!_reader.TryAdvance(TokenKind.Word, "if"))
            {
                branches.Add(ParseIfBranch(null, elseLine, "'@else'"));
                break;
            }

            branches.Add(ParseIfBranch(_expressions.Parse(), elseLine, "'@else if'"));
        }

        return new IfStatement(id, line, branches);
    }

    private IfBranch ParseIfBranch(ScriptExpression condition, int line, string owner)
    {
        return new IfBranch(condition, line, ParseBlock(line, owner, out int endLine), endLine);
    }

    private MenuStatement ParseMenu()
    {
        const string owner = "'@menu'";

        LineId id = NextId();
        int line = _reader.Advance().Line;
        IReadOnlyDictionary<string, IReadOnlyList<string>> options = ParseOptions(owner);
        var choices = new List<MenuChoice>();
        OpenBlock(owner);

        while (!TryCloseBlock(line, owner))
        {
            choices.Add(ParseChoice());
            EndLineInsideBlock();
        }

        if (choices.Count == 0)
            throw _reader.ErrorAt(line, "'@menu' has no choices.");

        return new MenuStatement(id, line, choices, _closingLine) { Options = options };
    }

    private MenuChoice ParseChoice()
    {
        if (_reader.Current.Kind != TokenKind.String)
            throw _reader.Error("Expected a choice, like '\"Go to the river\" { ... }' with the '{' on the same line.");

        Token text = _reader.Advance();
        IReadOnlyDictionary<string, IReadOnlyList<string>> options = ParseOptions("this choice");
        ScriptExpression condition = _reader.TryAdvance(TokenKind.Command, "if") ? _expressions.Parse() : null;

        return new MenuChoice(text.Value, condition, text.Line, ParseBlock(text.Line, "This choice", out int endLine), endLine) { Options = options };
    }

    private CommandStatement ParseSimpleCommand()
    {
        Token command = _reader.Advance();
        IReadOnlyList<string> arguments = ParseValues();
        IReadOnlyDictionary<string, IReadOnlyList<string>> keywords = ParseOptions($"'@{command.Value}'");

        return new CommandStatement(NextId(), command.Line, command.Value, arguments, keywords);
    }

    private IReadOnlyDictionary<string, IReadOnlyList<string>> ParseOptions(string owner)
    {
        var options = new Dictionary<string, IReadOnlyList<string>>();

        while (_reader.Current.Kind == TokenKind.Keyword)
        {
            if (options.ContainsKey(_reader.Current.Value))
                throw _reader.Error($"'#{_reader.Current.Value}' is used twice in {owner}.");

            string option = _reader.Advance().Value;
            options.Add(option, ParseValues());
        }

        return options;
    }

    private IReadOnlyList<string> ParseValues()
    {
        var values = new List<string>();

        while (_reader.Current.Kind is TokenKind.Word or TokenKind.Number or TokenKind.String)
            values.Add(_reader.Advance().Value);

        return values;
    }

    private LineId NextId() => new(_labelName, ++_statementCount);
}
