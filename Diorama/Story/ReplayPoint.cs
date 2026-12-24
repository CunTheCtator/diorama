using System.Collections.Generic;

namespace Diorama;

public sealed record ReplayPoint(
    Script Script,
    Checkpoint Start,
    IReadOnlyList<PickedChoice> Choices,
    Checkpoint Last,
    LineId? Target,
    bool HasStartingValues
);
