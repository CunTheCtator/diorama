using System.Collections.Generic;

namespace Diorama;

public sealed record CommandStatement(
    LineId Id,
    int Line,
    string Name,
    IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Keywords
) : Statement(Id, Line);
