using System.Collections.Generic;

namespace Diorama.Editor;

public sealed record NameUses(NovelFile File, IReadOnlyList<int> Offsets, string Description);
