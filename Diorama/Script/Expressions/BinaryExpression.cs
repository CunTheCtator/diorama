using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record BinaryExpression(string Operator, ScriptExpression Left, ScriptExpression Right)
    : ScriptExpression
{
    public override IEnumerable<string> Variables => Left.Variables.Concat(Right.Variables);
    public override IEnumerable<PluginFunctionExpression> PluginFunctions => Left.PluginFunctions.Concat(Right.PluginFunctions);

    public override object Evaluate(VariableStore variables)
    {
        object left = Left.Evaluate(variables);

        if (Operator == "&&")
            return ScriptValue.ToBool(left, Operator) && ScriptValue.ToBool(Right.Evaluate(variables), Operator);

        if (Operator == "||")
            return ScriptValue.ToBool(left, Operator) || ScriptValue.ToBool(Right.Evaluate(variables), Operator);

        object right = Right.Evaluate(variables);

        if (Operator is "==" or "!=")
            return AreEqual(left, right) == (Operator == "==");

        if (Operator == "+" && left is string leftText && right is string rightText)
            return leftText + rightText;

        return Calculate(
            ScriptValue.ToNumber(left, Operator),
            ScriptValue.ToNumber(right, Operator)
        );
    }

    private object Calculate(double left, double right) => Operator switch
    {
        "+" => ScriptValue.CheckNumber(left + right, Operator),
        "-" => ScriptValue.CheckNumber(left - right, Operator),
        "*" => ScriptValue.CheckNumber(left * right, Operator),
        "/" => ScriptValue.CheckNumber(left / right, Operator),
        "%" => ScriptValue.CheckNumber(left % right, Operator),
        "<" => left < right,
        ">" => left > right,
        "<=" => left <= right,
        ">=" => left >= right,
        _ => throw new InvalidOperationException($"Unknown operator '{Operator}'.")
    };

    private bool AreEqual(object left, object right)
    {
        if (left.GetType() != right.GetType())
        {
            throw new CommandException(
                $"'{Operator}' can't compare {ScriptValue.Describe(left)} with {ScriptValue.Describe(right)}."
            );
        }

        return left.Equals(right);
    }
}
