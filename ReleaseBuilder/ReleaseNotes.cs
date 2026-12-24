using System.Collections.Generic;

namespace Diorama.ReleaseBuilder;

public sealed record ReleaseNotes(IReadOnlyList<string> UnusedImages, IReadOnlyList<string> UnusedLabels)
{
    public bool IsEmpty => UnusedImages.Count == 0 && UnusedLabels.Count == 0;
}
