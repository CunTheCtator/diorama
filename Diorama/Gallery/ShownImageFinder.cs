using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class ShownImageFinder
{
    private readonly Script _script;
    private readonly GameFiles _files;
    private readonly AliasTable _globalAliases;
    private readonly HashSet<string> _foundLabels = new();
    private readonly Queue<Label> _waitingLabels = new();
    private readonly List<string> _paths = new();

    private ShownImageFinder(Script script, GameFiles files, AliasTable globalAliases)
    {
        _script = script;
        _files = files;
        _globalAliases = globalAliases;
    }

    public static IReadOnlyList<string> Find(Script script, string startLabel, GameFiles files, AliasTable globalAliases)
    {
        var finder = new ShownImageFinder(script, files, globalAliases);

        foreach (string label in script.Labels.Keys.Prepend(startLabel))
        {
            finder.Enter(label);

            while (finder._waitingLabels.TryDequeue(out Label next))
                finder.Run(next.Statements, new Dictionary<string, HashSet<string>>());
        }

        return finder._paths;
    }

    private void Enter(string label)
    {
        if (_script.Labels.TryGetValue(label, out Label found) && _foundLabels.Add(label))
            _waitingLabels.Enqueue(found);
    }

    private Dictionary<string, HashSet<string>> Run(IReadOnlyList<Statement> statements, Dictionary<string, HashSet<string>> aliases)
    {
        foreach (Statement statement in statements)
        {
            aliases = statement switch
            {
                CommandStatement command => Run(command, aliases),
                IfStatement or MenuStatement => RunBranches(statement, aliases),
                _ => aliases
            };

            if (aliases is null)
                return null;
        }

        return aliases;
    }

    private Dictionary<string, HashSet<string>> RunBranches(Statement statement, Dictionary<string, HashSet<string>> aliases)
    {
        bool canSkipAll = statement is IfStatement branching && branching.Branches[^1].Condition is not null;
        Dictionary<string, HashSet<string>> aliasesAfter = canSkipAll ? aliases : null;

        foreach (IReadOnlyList<Statement> block in statement.GetBlocks())
        {
            if (Run(block, new Dictionary<string, HashSet<string>>(aliases)) is Dictionary<string, HashSet<string>> aliasesInBlock)
                aliasesAfter = aliasesAfter is null ? aliasesInBlock : Merge(aliasesAfter, aliasesInBlock);
        }

        return aliasesAfter;
    }

    private Dictionary<string, HashSet<string>> Run(CommandStatement command, Dictionary<string, HashSet<string>> aliases)
    {
        switch (command.Name)
        {
            case "alias" when command.Arguments.Count == 2:
                aliases[command.Arguments[0]] = new HashSet<string> { command.Arguments[1] };
                return aliases;
            case "scene" when command.Arguments.Count > 0:
                string name = command.Arguments[0];
                _paths.AddRange(GetPaths(aliases, name).Select(path => path ?? BackgroundImages.Find(_files, _globalAliases, name)));
                return aliases;
            case "jump" when command.Arguments.Count > 0:
                Enter(command.Arguments[0]);
                return null;
            case "end":
                return null;
            default:
                return aliases;
        }
    }

    private static Dictionary<string, HashSet<string>> Merge(
        Dictionary<string, HashSet<string>> first, Dictionary<string, HashSet<string>> second)
    {
        return first.Keys.Union(second.Keys).ToDictionary(
            name => name,
            name => GetPaths(first, name).Union(GetPaths(second, name)).ToHashSet()
        );
    }

    private static HashSet<string> GetPaths(Dictionary<string, HashSet<string>> aliases, string name)
    {
        return aliases.GetValueOrDefault(name) ?? new HashSet<string> { null };
    }
}
