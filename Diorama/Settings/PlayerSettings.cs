using System.Text.Json.Nodes;

namespace Diorama;

public sealed record PlayerSettings
{
    public float TextSpeed { get; init; }
    public float AutoSpeed { get; init; } = 1f;
    public float MusicVolume { get; init; } = 1f;
    public float EffectVolume { get; init; } = 1f;
    public float VoiceVolume { get; init; } = 1f;
    public bool SkipsUnread { get; init; }
    public bool IsFullScreen { get; init; } = true;
    public bool MovesText { get; init; } = true;
    public JsonObject Plugins { get; init; }
}
