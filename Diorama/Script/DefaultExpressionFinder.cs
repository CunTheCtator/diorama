using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class DefaultExpressionFinder
{
    private readonly Script _script;
    private readonly Dictionary<string, HashSet<string>> _shownAtStart = new();
    private readonly Queue<Label> _waitingLabels = new();
    private readonly Dictionary<string, ScriptPlace> _places = new();

    private Label _label;

    private DefaultExpressionFinder(Script script)
    {
        _script = script;
    }

    public static IReadOnlyDictionary<string, ScriptPlace> Find(Script script, string startLabel)
    {
        var finder = new DefaultExpressionFinder(script);
        finder.Enter(startLabel, new HashSet<string>());

        while (finder._waitingLabels.TryDequeue(out Label next))
            finder.Run(next);

        finder._places.Clear();

        foreach (Label label in script.Labels.Values.Where(label => finder._shownAtStart.ContainsKey(label.Name)))
            finder.Run(label);

        return finder._places;
    }

    private void Enter(string label, HashSet<string> shown)
    {
        if (label is null || !_script.Labels.TryGetValue(label, out Label found))
            return;

        if (!_shownAtStart.TryGetValue(label, out HashSet<string> shownBefore))
            _shownAtStart.Add(label, shown.ToHashSet());
        else if (shownBefore.IsSubsetOf(shown))
            return;
        else
            shownBefore.IntersectWith(shown);

        _waitingLabels.Enqueue(found);
    }

    private void Run(Label label)
    {
        _label = label;
        Run(label.Statements, _shownAtStart[label.Name].ToHashSet());
    }

    private HashSet<string> Run(IReadOnlyList<Statement> statements, HashSet<string> shown)
    {
        foreach (Statement statement in statements)
        {
            shown = statement switch
            {
                CommandStatement command => Run(command, shown),
                IfStatement or MenuStatement => RunBranches(statement, shown),
                _ => shown
            };

            if (shown is null)
                return null;
        }

        return shown;
    }

    private HashSet<string> RunBranches(Statement statement, HashSet<string> shown)
    {
        bool canSkipAll = statement is IfStatement branching && branching.Branches[^1].Condition is not null;
        HashSet<string> shownAfter = canSkipAll ? shown.ToHashSet() : null;

        foreach (IReadOnlyList<Statement> block in statement.GetBlocks())
        {
            if (Run(block, shown.ToHashSet()) is not HashSet<string> shownInBlock)
                continue;

            if (shownAfter is null)
                shownAfter = shownInBlock;
            else
                shownAfter.IntersectWith(shownInBlock);
        }

        return shownAfter;
    }

    private HashSet<string> Run(CommandStatement command, HashSet<string> shown)
    {
        string target = command.Arguments.Count > 0 ? command.Arguments[0] : null;

        switch (command.Name)
        {
            case "show" when target is not null:
                if (shown.Add(target) && command.Arguments.Count == 1)
                    _places.TryAdd(target, new ScriptPlace(_label.FileName, command.Line));

                return shown;
            case "hide" when target is not null:
                shown.Remove(target);
                return shown;
            case "scene":
                shown.Clear();
                return shown;
            case "jump":
                Enter(target, shown);
                return null;
            case "end":
                return null;
            default:
                return shown;
        }
    }
}
