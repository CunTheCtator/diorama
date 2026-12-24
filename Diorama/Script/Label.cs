using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record Label(
    string Name,
    string FileName,
    int Line,
    IReadOnlyList<Statement> Statements
)
{
    public RenamedCharacters RenamedCharacters { get; init; }

    public IEnumerable<Statement> GetLines() => GetLines(Statements);

    public IReadOnlyDictionary<int, string> GetLineHashes()
    {
        return GetLines().ToDictionary(line => line.Id.Position, line => LineHash.Get(line, RenamedCharacters));
    }

    private static IEnumerable<Statement> GetLines(IEnumerable<Statement> statements)
    {
        foreach (Statement statement in statements)
        {
            if (statement is DialogueStatement or NarrationStatement or MenuStatement)
                yield return statement;

            foreach (IReadOnlyList<Statement> block in statement.GetBlocks())
            {
                foreach (Statement line in GetLines(block))
                    yield return line;
            }
        }
    }
}
