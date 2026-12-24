using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class PreviewPath
{
    private readonly List<PreviewStep> _steps = new();

    public IReadOnlyList<PreviewStep> Steps => _steps;
    public int Line { get; private set; }

    private PreviewPath()
    {
    }

    public static PreviewPath Find(Script script, IReadOnlyList<Label> fileLabels, string startLabel, int cursorLine)
    {
        Label label = fileLabels.LastOrDefault(label => label.Line <= cursorLine) ?? fileLabels.FirstOrDefault()
            ?? throw new GameFileException("There is no label here yet.");
        var path = new PreviewPath { Line = GetShownLine(label, cursorLine) };

        path.AddWayInto(script, label, startLabel);
        path.AddUntil(label, label.Statements, path.Line);
        return path;
    }

    private static int GetShownLine(Label label, int cursorLine)
    {
        bool isBeforeStatements = label.Statements.Count == 0 || cursorLine < label.Statements[0].Line;
        return isBeforeStatements ? label.GetLines().FirstOrDefault()?.Line ?? label.Line : cursorLine;
    }

    private void AddWayInto(Script script, Label label, string startLabel)
    {
        ILookup<string, PreviewStep> jumps = script.Labels.Values
            .SelectMany(from => FindJumps(from.Statements).Select(jump => new PreviewStep(from, jump)))
            .ToLookup(step => ((CommandStatement)step.Statement).Arguments[0]);
        var visited = new HashSet<string> { label.Name };
        var way = new Stack<PreviewStep>();

        while (label.Name != startLabel && jumps[label.Name].FirstOrDefault(jump => !visited.Contains(jump.Label.Name)) is PreviewStep jump)
        {
            way.Push(jump);
            label = jump.Label;
            visited.Add(label.Name);
        }

        foreach (PreviewStep jump in way)
            AddUntil(jump.Label, jump.Label.Statements, jump.Statement.Id);
    }

    private static IEnumerable<CommandStatement> FindJumps(IEnumerable<Statement> statements)
    {
        foreach (Statement statement in statements)
        {
            if (statement is CommandStatement { Name: "jump", Arguments.Count: 1 } jump)
                yield return jump;

            foreach (CommandStatement inner in statement.GetBlocks().SelectMany(FindJumps))
                yield return inner;
        }
    }

    private bool AddUntil(Label label, IReadOnlyList<Statement> statements, LineId target)
    {
        int start = _steps.Count;

        foreach (Statement statement in statements)
        {
            _steps.Add(new PreviewStep(label, statement));

            if (statement.Id == target || statement.GetBlocks().Any(block => AddUntil(label, block, target)))
                return true;

            AddUsualBlock(label, statement);
        }

        _steps.RemoveRange(start, _steps.Count - start);
        return false;
    }

    private void AddUntil(Label label, IReadOnlyList<Statement> statements, int line)
    {
        foreach (Statement statement in statements.TakeWhile(statement => statement.Line <= line))
        {
            _steps.Add(new PreviewStep(label, statement));
            IReadOnlyList<Block> blocks = GetBlocks(statement);

            if (blocks.LastOrDefault(block => block.Line <= line && line <= block.EndLine) is Block entered)
                AddUntil(label, line > entered.Line ? entered.Statements : Array.Empty<Statement>(), line);
            else if (line > GetEndLine(statement))
                AddUsualBlock(label, statement);
        }
    }

    private static int GetEndLine(Statement statement) => statement switch
    {
        IfStatement branching => branching.Branches[^1].EndLine,
        MenuStatement menu => menu.EndLine,
        _ => statement.Line
    };

    private void AddUsualBlock(Label label, Statement statement)
    {
        if (statement.GetBlocks().FirstOrDefault(block => !Leaves(block)) is not { } block)
            return;

        foreach (Statement inner in block)
        {
            _steps.Add(new PreviewStep(label, inner));
            AddUsualBlock(label, inner);
        }
    }

    private static bool Leaves(IReadOnlyList<Statement> statements) => statements.LastOrDefault() switch
    {
        CommandStatement { Name: "jump" or "end" } => true,
        IfStatement branching => branching.Branches[^1].Condition is null && branching.GetBlocks().All(Leaves),
        MenuStatement menu => menu.GetBlocks().All(Leaves),
        _ => false
    };

    private static IReadOnlyList<Block> GetBlocks(Statement statement) => statement switch
    {
        IfStatement branching => branching.Branches.Select(branch => new Block(branch.Line, branch.EndLine, branch.Statements)).ToArray(),
        MenuStatement menu => menu.Choices.Select(choice => new Block(choice.Line, choice.EndLine, choice.Statements)).ToArray(),
        _ => Array.Empty<Block>()
    };

    private sealed record Block(int Line, int EndLine, IReadOnlyList<Statement> Statements);
}
