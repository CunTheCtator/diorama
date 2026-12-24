using System;
using System.Collections.Generic;

namespace Diorama.Editor;

public sealed record NovelCheck(
    IReadOnlyList<Problem> Problems,
    IReadOnlySet<string> UnusedLabels,
    IReadOnlyList<StartingValue> StartingValues,
    PluginCatalog Plugins
)
{
    public static readonly NovelCheck Empty = new(Array.Empty<Problem>(), new HashSet<string>(), Array.Empty<StartingValue>(), PluginCatalog.Empty);
}
