using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class ScriptChecker
{
    private readonly Script _script;
    private readonly CommandRegistry _commands;
    private readonly IReadOnlyDictionary<string, CharacterProfile> _characters;
    private readonly HashSet<string> _knownVariables;
    private readonly HashSet<string> _endings;
    private readonly HashSet<string> _outsideLabels;
    private readonly List<GameFileException> _problems = new();

    private Label _label;

    private ScriptChecker(
        Script script,
        CommandRegistry commands,
        IReadOnlyDictionary<string, CharacterProfile> characters,
        IEnumerable<string> outsideVariables,
        IEnumerable<string> endings,
        IEnumerable<string> outsideLabels)
    {
        _script = script;
        _commands = commands;
        _characters = characters;
        _knownVariables = outsideVariables?.ToHashSet();
        _endings = endings?.ToHashSet();
        _outsideLabels = outsideLabels.ToHashSet();
    }

    public static void Check(
        Script script,
        CommandRegistry commands,
        IReadOnlyDictionary<string, CharacterProfile> characters,
        IEnumerable<string> outsideVariables = null,
        IEnumerable<string> endings = null)
    {
        string[] none = Array.Empty<string>();
        GameProblemsException.ThrowIfAny(FindProblems(script, commands, characters, outsideVariables ?? none, endings ?? none, none));
    }

    public static IReadOnlyList<GameFileException> FindProblems(
        Script script,
        CommandRegistry commands,
        IReadOnlyDictionary<string, CharacterProfile> characters,
        IEnumerable<string> outsideVariables,
        IEnumerable<string> endings,
        IEnumerable<string> outsideLabels)
    {
        var checker = new ScriptChecker(script, commands, characters, outsideVariables, endings, outsideLabels);

        foreach (Label label in script.Labels.Values)
            checker.FindAssignedVariables(label.Statements);

        foreach (Label label in script.Labels.Values)
            checker.CheckLabel(label);

        return checker._problems;
    }

    private void FindAssignedVariables(IEnumerable<Statement> statements)
    {
        foreach (Statement statement in statements)
        {
            if (statement is AssignmentStatement assignment)
                _knownVariables?.Add(assignment.Variable);
            else if (statement is CommandStatement command)
                _knownVariables?.UnionWith(_commands.FindVariables(command));

            foreach (IReadOnlyList<Statement> block in statement.GetBlocks())
                FindAssignedVariables(block);
        }
    }

    private void CheckLabel(Label label)
    {
        _label = label;
        CheckStatements(label.Statements);
        CheckEnding(label.Statements, label.Line, $"Label '{label.Name}'");
    }

    private void CheckStatements(IEnumerable<Statement> statements)
    {
        foreach (Statement statement in statements)
        {
            CheckStatement(statement);

            foreach (IReadOnlyList<Statement> block in statement.GetBlocks())
                CheckStatements(block);
        }
    }

    private void CheckStatement(Statement statement)
    {
        switch (statement)
        {
            case CommandStatement command:
                CheckCommand(command);
                break;
            case AssignmentStatement assignment:
                CheckReadOnly(new[] { assignment.Variable }, assignment.Line);
                CheckExpression(assignment.Value, assignment.Line);
                break;
            case NarrationStatement narration:
                CheckText(narration.Text, narration.Line);
                break;
            case DialogueStatement dialogue:
                if (_characters?.ContainsKey(dialogue.Speaker) == false)
                    AddProblem(dialogue.Line, $"Unknown character '{dialogue.Speaker}'.");

                CheckText(dialogue.Text, dialogue.Line);
                break;
            case IfStatement branching:
                foreach (IfBranch branch in branching.Branches)
                    CheckCondition(branch.Condition, branch.Line);
                break;
            case MenuStatement menu:
                CheckOptions(_commands.MenuOptions, menu.Options, menu.Line);

                foreach (MenuChoice choice in menu.Choices)
                {
                    CheckOptions(_commands.ChoiceOptions, choice.Options, choice.Line);
                    CheckText(choice.Text, choice.Line);
                    CheckCondition(choice.Condition, choice.Line);
                }
                break;
        }
    }

    private void CheckOptions(OptionRegistry registry, IReadOnlyDictionary<string, IReadOnlyList<string>> options, int line)
    {
        foreach ((string name, IReadOnlyList<string> values) in options)
        {
            try
            {
                registry.Check(name, values, checksFiles: false);
            }
            catch (CommandException exception)
            {
                AddProblem(line, exception.Message);
            }
        }
    }

    private void CheckText(string text, int line)
    {
        CheckVariables(TextFormatter.FindVariables(text), line);

        if (TextTagParser.FindProblem(text, _commands.TextTags) is string problem)
            AddProblem(line, problem);
    }

    private void CheckCondition(ScriptExpression condition, int line)
    {
        if (condition is not null)
            CheckExpression(condition, line);
    }

    private void CheckExpression(ScriptExpression expression, int line)
    {
        CheckVariables(expression.Variables, line);

        foreach (string problem in expression.PluginFunctions.SelectMany(call => _commands.Functions.FindProblems(call, IsKnownVariable)))
            AddProblem(line, problem);
    }

    private bool IsKnownVariable(string name) => _knownVariables?.Contains(name) != false || _commands.Functions.HasValue(name);

    private void CheckReadOnly(IEnumerable<string> variables, int line)
    {
        foreach (string name in variables.Where(_commands.Functions.HasValue))
            AddProblem(line, VariableStore.DescribeReadOnly(name));
    }

    private void CheckVariables(IEnumerable<string> names, int line)
    {
        foreach (string name in names.Distinct())
        {
            if (!IsKnownVariable(name))
                AddProblem(line, DescribeUnsetVariable(name));
        }
    }

    private void CheckEnding(IReadOnlyList<Statement> statements, int line, string owner)
    {
        switch (statements.LastOrDefault())
        {
            case CommandStatement { Name: "jump" or "end" }:
                break;
            case IfStatement branching:
                if (branching.Branches[^1].Condition is not null)
                    AddProblem(branching.Line, $"This '@if' finishes label '{_label.Name}', so it needs an '@else'.");

                foreach (IfBranch branch in branching.Branches)
                    CheckEnding(branch.Statements, branch.Line, "This branch");
                break;
            case MenuStatement menu:
                foreach (MenuChoice choice in menu.Choices)
                    CheckEnding(choice.Statements, choice.Line, $"The choice \"{choice.Text}\"");
                break;
            default:
                AddProblem(line, $"{owner} must finish with '@jump' or '@end'.");
                break;
        }
    }

    private void CheckCommand(CommandStatement command)
    {
        switch (command.Name)
        {
            case "jump":
                CheckJump(command);
                break;
            case "end":
                CheckEnd(command);
                break;
            case "alias":
                if (command.Arguments.Count != 2 || command.Keywords.Count > 0)
                    AddProblem(command.Line, "'@alias' needs a name and a path, like '@alias map \"images/cgs/map.png\"'.");
                break;
            default:
                if (!_commands.TryGet(command.Name, out _))
                    AddProblem(command.Line, $"Unknown command '@{command.Name}'.");
                else if (_commands.FindUsageProblem(command) is string problem)
                    AddProblem(command.Line, problem);
                else
                    CheckReadOnly(_commands.FindVariables(command), command.Line);
                break;
        }
    }

    private void CheckEnd(CommandStatement command)
    {
        if (command.Arguments.Count > 1 || command.Keywords.Count > 0)
            AddProblem(command.Line, "'@end' can only have the name of an ending after it, like '@end trueEnding'.");
        else if (command.Arguments.Count == 1 && _endings?.Contains(command.Arguments[0]) == false)
            AddProblem(command.Line, $"The ending '{command.Arguments[0]}' isn't listed under 'endings' in {GalleryConfig.FileName}.");
    }

    private void CheckJump(CommandStatement command)
    {
        if (command.Arguments.Count != 1 || command.Keywords.Count > 0)
            AddProblem(command.Line, "'@jump' needs exactly one label name, like '@jump river'.");
        else if (!_script.Labels.ContainsKey(command.Arguments[0]) && !_outsideLabels.Contains(command.Arguments[0]))
            AddProblem(command.Line, $"'@jump {command.Arguments[0]}' goes to a label that doesn't exist.");
    }

    internal static string DescribeUnsetVariable(string name) => $"The variable '{name}' is never set in any script.";

    private void AddProblem(int line, string message) => _problems.Add(new ScriptException(_label.FileName, line, message));
}
