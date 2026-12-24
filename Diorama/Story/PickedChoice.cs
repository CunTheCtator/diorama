using System.Collections.Generic;

namespace Diorama;

public sealed record PickedChoice(int Index, string Text, IReadOnlyList<string> PickedBefore);
