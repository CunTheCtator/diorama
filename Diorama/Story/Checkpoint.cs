using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Diorama;

public sealed record Checkpoint(SaveData State, IReadOnlyDictionary<string, object> Globals, JsonObject PluginGlobals)
{
    public LineId Position => new(State.Label, State.Position);
}
