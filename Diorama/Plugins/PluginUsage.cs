using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record PluginUsage(string Name, IReadOnlyList<PluginValue> Arguments, IReadOnlyList<PluginValue> Options)
{
    public PluginValue FindArgument(int index)
    {
        if (index < Arguments.Count)
            return Arguments[index];

        return Arguments.LastOrDefault() is { IsList: true } list ? list : null;
    }

    public PluginValue FindOption(string name) => Options.FirstOrDefault(option => option.Name == name);
}
