using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record PluginFunctionExpression(string Name, IReadOnlyList<ScriptExpression> Arguments) : ScriptExpression
{
    public override IEnumerable<string> Variables => Arguments
        .Where(argument => argument is not VariableExpression)
        .SelectMany(argument => argument.Variables);

    public override IEnumerable<PluginFunctionExpression> PluginFunctions => Arguments
        .SelectMany(argument => argument.PluginFunctions)
        .Prepend(this);

    public override object Evaluate(VariableStore variables) => variables.Functions.Call(this, variables);
}
