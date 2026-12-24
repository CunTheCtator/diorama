using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public abstract record Statement(LineId Id, int Line)
{
    public virtual IEnumerable<IReadOnlyList<Statement>> GetBlocks() => Enumerable.Empty<IReadOnlyList<Statement>>();

    public virtual IEnumerable<ScriptExpression> GetExpressions() => Enumerable.Empty<ScriptExpression>();
}
