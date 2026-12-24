using System.Collections.Generic;

namespace Diorama;

public sealed record VariableExpression(string Name) : ScriptExpression
{
    public override IEnumerable<string> Variables => new[] { Name };

    public override object Evaluate(VariableStore variables) => variables.Get(Name);
}
