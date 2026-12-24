using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record MenuStatement(LineId Id, int Line, IReadOnlyList<MenuChoice> Choices, int EndLine)
    : Statement(Id, Line)
{
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Options { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    public override IEnumerable<IReadOnlyList<Statement>> GetBlocks() => Choices.Select(choice => choice.Statements);

    public override IEnumerable<ScriptExpression> GetExpressions() => Choices.Select(choice => choice.Condition).OfType<ScriptExpression>();
}

public sealed record MenuChoice(
    string Text,
    ScriptExpression Condition,
    int Line,
    IReadOnlyList<Statement> Statements,
    int EndLine
)
{
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Options { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
}
