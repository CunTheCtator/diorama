using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record IfStatement(LineId Id, int Line, IReadOnlyList<IfBranch> Branches)
    : Statement(Id, Line)
{
    public override IEnumerable<IReadOnlyList<Statement>> GetBlocks() => Branches.Select(branch => branch.Statements);

    public override IEnumerable<ScriptExpression> GetExpressions() => Branches.Select(branch => branch.Condition).OfType<ScriptExpression>();
}

public sealed record IfBranch(ScriptExpression Condition, int Line, IReadOnlyList<Statement> Statements, int EndLine);
