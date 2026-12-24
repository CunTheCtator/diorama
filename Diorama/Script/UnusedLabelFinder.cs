using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public static class UnusedLabelFinder
{
    public static IReadOnlyList<Label> Find(Script script, string startLabel, IEnumerable<string> outsideJumps)
    {
        HashSet<string> used = script.Labels.Values
            .SelectMany(label => FindJumps(label.Statements).Where(target => target != label.Name))
            .Concat(outsideJumps)
            .Append(startLabel)
            .ToHashSet();

        return script.Labels.Values.Where(label => !used.Contains(label.Name)).ToArray();
    }

    private static IEnumerable<string> FindJumps(IEnumerable<Statement> statements)
    {
        foreach (Statement statement in statements)
        {
            if (statement is CommandStatement { Name: "jump", Arguments.Count: > 0 } jump)
                yield return jump.Arguments[0];

            foreach (string target in statement.GetBlocks().SelectMany(FindJumps))
                yield return target;
        }
    }
}
