using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record PluginContentFile(string PluginId, Type PluginType, string Name, string Path, bool HasRecords, IReadOnlyList<PluginValue> Values)
{
    public string Shape => string.Join('\n', Values.Select(value => value.Shape).Prepend($"{Path}|{HasRecords}"));
}
