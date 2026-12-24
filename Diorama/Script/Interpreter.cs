using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class Interpreter
{
    private const int MaxStatementsWithoutText = 10000;

    private readonly Script _script;
    private readonly CommandRegistry _commands;
    private readonly VariableStore _variables;
    private readonly AliasTable _aliases;
    private readonly Stack<Block> _blocks = new();

    private Label _label;

    public Statement CurrentLine { get; private set; }
    public ChoiceMenu CurrentMenu { get; private set; }
    public IReadOnlyList<Choice> CurrentChoices => CurrentMenu?.VisibleChoices;
    public LineId? Position { get; private set; }
    public bool IsRunning { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsFinished { get; private set; }
    public string Ending { get; private set; }
    public ScriptPlace Place { get; private set; }

    public Func<string, MenuChoice, bool> WasPicked { get; init; } = (_, _) => false;

    public event Action<string> LabelEntered;
    public event Action<CommandStatement> CommandFinished;

    public Interpreter(
        Script script,
        CommandRegistry commands,
        VariableStore variables,
        AliasTable aliases,
        string startLabel)
    {
        if (!script.Labels.ContainsKey(startLabel))
            throw new GameFileException(DescribeMissingStart(startLabel));

        _script = script;
        _commands = commands;
        _variables = variables;
        _aliases = aliases;
        OpenLabel(startLabel);
    }

    public static string DescribeMissingStart(string label) => $"The starting label '{label}' doesn't exist in any script.";

    public void Advance()
    {
        if (CurrentChoices is not null)
            throw new InvalidOperationException("The script is waiting for a choice.");

        CurrentLine = null;
        Position = null;
        IsPaused = false;
        IsRunning = true;

        try
        {
            RunUntilText();
        }
        finally
        {
            IsRunning = false;
        }
    }

    public void Pause() => IsPaused = true;

    public void Stop() => IsFinished = true;

    public bool TryMoveTo(LineId id)
    {
        if (!_script.Labels.TryGetValue(id.Label, out Label label))
            return false;

        _blocks.Clear();
        _label = label;
        return TryMoveTo(id, label.Statements);
    }

    public void Choose(int index) => Choose(CurrentChoices[index]);

    public void Choose(Choice choice)
    {
        CurrentMenu = null;
        EnterBlock(choice.Source.Statements);
        Advance();
    }

    private bool TryMoveTo(LineId id, IReadOnlyList<Statement> statements)
    {
        var block = new Block(statements);
        _blocks.Push(block);

        while (!block.IsFinished)
        {
            Statement statement = block.Next;

            if (statement.Id == id)
                return statement is DialogueStatement or NarrationStatement or MenuStatement;

            block.ReadNext();

            if (statement.GetBlocks().Any(inner => TryMoveTo(id, inner)))
                return true;
        }

        _blocks.Pop();
        return false;
    }

    private void RunUntilText()
    {
        for (int count = 0; !IsFinished && !IsPaused && Position is null; count++)
        {
            Statement statement = ReadNext();

            if (count >= MaxStatementsWithoutText)
                throw Error(statement.Line, "The script is looping without ever showing any text.");

            Run(statement);

            if (CurrentLine is not null || CurrentChoices is not null)
                Position = statement.Id;
        }
    }

    private Statement ReadNext()
    {
        while (_blocks.Peek().IsFinished)
            _blocks.Pop();

        return _blocks.Peek().ReadNext();
    }

    private void Run(Statement statement)
    {
        Place = new ScriptPlace(_label.FileName, statement.Line);

        try
        {
            Execute(statement);
        }
        catch (Exception exception) when (exception is CommandException or GameFileException and not ScriptException)
        {
            throw Error(statement.Line, exception.Message);
        }
    }

    private void Execute(Statement statement)
    {
        switch (statement)
        {
            case DialogueStatement dialogue:
                CurrentLine = dialogue with { Text = Format(dialogue.Text) };
                break;
            case NarrationStatement narration:
                CurrentLine = narration with { Text = Format(narration.Text) };
                break;
            case AssignmentStatement assignment:
                _variables.Set(assignment.Variable, assignment.Value.Evaluate(_variables));
                break;
            case IfStatement branching:
                EnterMatchingBranch(branching);
                break;
            case MenuStatement menu:
                OpenMenu(menu);
                break;
            case CommandStatement command:
                ExecuteCommand(command);
                break;
        }
    }

    private void ExecuteCommand(CommandStatement command)
    {
        switch (command.Name)
        {
            case "jump":
                EnterLabel(command.Arguments[0]);
                break;
            case "end":
                IsFinished = true;
                Ending = command.Arguments.Count > 0 ? command.Arguments[0] : null;
                break;
            case "alias":
                _aliases.AddLocal(command.Arguments[0], command.Arguments[1]);
                break;
            default:
                if (!_commands.TryGet(command.Name, out CommandHandler handler))
                    throw new CommandException($"Unknown command '@{command.Name}'.");

                handler(command);
                CommandFinished?.Invoke(command);
                break;
        }
    }

    private void EnterMatchingBranch(IfStatement branching)
    {
        foreach (IfBranch branch in branching.Branches)
        {
            if (IsMet(branch.Condition, branch.Line))
            {
                EnterBlock(branch.Statements);
                return;
            }
        }
    }

    private void OpenMenu(MenuStatement menu)
    {
        Choice[] choices = menu.Choices
            .Where(choice => IsMet(choice.Condition, choice.Line))
            .Select(choice => new Choice(choice, FormatChoice(choice), WasPicked(_label.Name, choice)))
            .ToArray();

        if (choices.Length == 0)
            throw new CommandException("Every choice in this '@menu' is hidden, so there is nothing to pick.");

        var opened = new ChoiceMenu(choices);

        foreach (Choice choice in choices)
        {
            RunOptions(_commands.ChoiceOptions, choice, choice.Source.Options, choice.Source.Line);
            RunOnLine(choice.Source.Line, () => choice.Expand(_commands.TextTags));
        }

        RunOptions(_commands.MenuOptions, opened, menu.Options, menu.Line);

        if (!opened.CanBePicked)
            throw new CommandException("Every choice in this '@menu' is hidden or disabled, so there is nothing to pick.");

        opened.Finish();
        CurrentMenu = opened;
        IsPaused = false;
    }

    private void RunOptions(OptionRegistry registry, object target, IReadOnlyDictionary<string, IReadOnlyList<string>> options, int line)
    {
        RunOnLine(line, () =>
        {
            foreach ((string name, IReadOnlyList<string> values) in options)
                registry.Run(target, name, values);
        });
    }

    private string Format(string text) => _commands.TextTags.Expand(TextFormatter.Format(text, _variables));

    private string FormatChoice(MenuChoice choice)
    {
        string text = null;
        RunOnLine(choice.Line, () => text = Format(choice.Text));
        return text;
    }

    private void RunOnLine(int line, Action action)
    {
        Place = new ScriptPlace(_label.FileName, line);

        try
        {
            action();
        }
        catch (Exception exception) when (exception is CommandException or GameFileException and not ScriptException)
        {
            throw Error(line, exception.Message);
        }
    }

    private bool IsMet(ScriptExpression condition, int line)
    {
        try
        {
            return condition is null || condition.IsTrue(_variables);
        }
        catch (CommandException exception)
        {
            throw Error(line, exception.Message);
        }
    }

    private void EnterLabel(string name)
    {
        _aliases.ClearLocal();
        OpenLabel(name);
        LabelEntered?.Invoke(name);
    }

    private void OpenLabel(string name)
    {
        _label = _script.Labels[name];
        _blocks.Clear();
        EnterBlock(_label.Statements);
    }

    private void EnterBlock(IReadOnlyList<Statement> statements) => _blocks.Push(new Block(statements));

    private ScriptException Error(int line, string message) => new(_label.FileName, line, message);

    private sealed class Block
    {
        private readonly IReadOnlyList<Statement> _statements;
        private int _nextIndex;

        public Statement Next => _statements[_nextIndex];
        public bool IsFinished => _nextIndex >= _statements.Count;

        public Block(IReadOnlyList<Statement> statements)
        {
            _statements = statements;
        }

        public Statement ReadNext() => _statements[_nextIndex++];
    }
}
