namespace Diorama;

public readonly record struct TextStop(int Index, float? Seconds)
{
    public bool WaitsForClick => Seconds is null;
}
