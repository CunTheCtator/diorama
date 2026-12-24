using System.Collections.Generic;

namespace Diorama;

public sealed record UnaryExpression(string Operator, ScriptExpression Operand) : ScriptExpression
{
    public override IEnumerable<string> Variables => Operand.Variables;
    public override IEnumerable<PluginFunctionExpression> PluginFunctions => Operand.PluginFunctions;

    public override object Evaluate(VariableStore variables)
    {
        object value = Operand.Evaluate(variables);

        return Operator switch
        {
            "!" => !ScriptValue.ToBool(value, Operator),
            "-" => -ScriptValue.ToNumber(value, Operator),
            _ => ScriptValue.ToNumber(value, Operator)
        };
    }
}
