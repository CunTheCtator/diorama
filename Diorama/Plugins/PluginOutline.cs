using System;
using System.Collections.Generic;
using System.Reflection;

namespace Diorama;

public sealed record PluginOutline(
    Type Type,
    string Id,
    IReadOnlyDictionary<string, string> StartingValues,
    Func<MethodInfo, bool> IsAsync
);
