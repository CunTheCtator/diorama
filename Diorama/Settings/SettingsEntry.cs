namespace Diorama;

public sealed record SettingsEntry(string Value, int Line, bool IsQuoted = false)
{
    public int KeyColumn { get; init; }
    public int KeyLength { get; init; }
    public int ValueColumn { get; init; }
    public int ValueLength { get; init; }
}
