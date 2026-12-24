using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Diorama;

public sealed record SaveData : SceneSnapshot
{
    public required DateTime SavedAt { get; init; }
    public required string Label { get; init; }
    public required int Position { get; init; }
    public IReadOnlyDictionary<int, string> LabelLines { get; init; } = new Dictionary<int, string>();
    public bool? IsAtMenu { get; init; }
    public required IReadOnlyDictionary<string, object> Variables { get; init; }
    public required IReadOnlyDictionary<string, string> Aliases { get; init; }
    public IReadOnlyDictionary<string, string> Outfits { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> HeldItems { get; init; } = new Dictionary<string, string>();
    public required IReadOnlyDictionary<string, JsonNode> Plugins { get; init; }
    public IReadOnlyDictionary<string, JsonObject> PluginValues { get; init; } = new Dictionary<string, JsonObject>();
    public IReadOnlyList<SceneSnapshot> Backlog { get; init; } = Array.Empty<SceneSnapshot>();
}
