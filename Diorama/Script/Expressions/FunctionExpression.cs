using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record FunctionExpression(string Name, IReadOnlyList<ScriptExpression> Arguments) : ScriptExpression
{
    public override IEnumerable<string> Variables => Arguments.SelectMany(argument => argument.Variables);
    public override IEnumerable<PluginFunctionExpression> PluginFunctions => Arguments.SelectMany(argument => argument.PluginFunctions);

    public override object Evaluate(VariableStore variables)
    {
        double[] numbers = Arguments
            .Select(argument => ScriptValue.ToNumber(argument.Evaluate(variables), Name))
            .ToArray();

        return ScriptValue.CheckNumber(MathFunctions.Call(Name, numbers), Name);
    }
}
