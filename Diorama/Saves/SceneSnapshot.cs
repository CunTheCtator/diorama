using System.Collections.Generic;

namespace Diorama;

public record SceneSnapshot
{
    public SavedLine Line { get; init; }
    public string Background { get; init; }
    public required IReadOnlyList<SavedCharacter> Characters { get; init; }
    public SavedCamera Camera { get; init; }
    public string Music { get; init; }
    public IReadOnlyList<SavedLine> Page { get; init; }
}

public sealed record SavedCharacter(string Name, string Expression, string Image, StagePosition Position)
{
    public float? X { get; init; }
    public float Y { get; init; }
    public float Size { get; init; } = 1f;
    public SavedBob Bob { get; init; }
}

public sealed record SavedBob(float Height, float Seconds, int? Times);

public sealed record SavedCamera(float X, float Y, float Zoom);
