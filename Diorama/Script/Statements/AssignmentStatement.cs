using System.Collections.Generic;

namespace Diorama;

public sealed record AssignmentStatement(LineId Id, int Line, string Variable, ScriptExpression Value)
    : Statement(Id, Line)
{
    public override IEnumerable<ScriptExpression> GetExpressions() => new[] { Value };
}
