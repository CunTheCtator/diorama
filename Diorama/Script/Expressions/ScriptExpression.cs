using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public abstract record ScriptExpression
{
    public abstract IEnumerable<string> Variables { get; }

    public virtual IEnumerable<PluginFunctionExpression> PluginFunctions => Enumerable.Empty<PluginFunctionExpression>();

    public abstract object Evaluate(VariableStore variables);

    public bool IsTrue(VariableStore variables) => ScriptValue.ToBool(Evaluate(variables), "@if");
}
