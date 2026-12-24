using System;

namespace Diorama;

public sealed class Bob
{
    private float _elapsedSeconds;

    public float Height { get; }
    public float Seconds { get; }
    public int? Times { get; }
    public bool IsFinished => Times is int times && _elapsedSeconds >= times * Seconds;
    public float Offset => IsFinished ? 0f : Height * (1f - MathF.Cos(_elapsedSeconds / Seconds * MathF.Tau)) / 2f;

    public Bob(float height, float seconds, int? times)
    {
        Height = height;
        Seconds = seconds;
        Times = times;
    }

    public void Update(float deltaSeconds) => _elapsedSeconds += deltaSeconds;
}
