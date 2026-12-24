using System;
using System.Collections.Generic;

namespace Diorama;

public sealed record LiteralExpression(object Value) : ScriptExpression
{
    public override IEnumerable<string> Variables => Array.Empty<string>();

    public override object Evaluate(VariableStore variables) => Value;
}
