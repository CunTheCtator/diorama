using System;

namespace Diorama.ReleaseBuilder;

public sealed record VolumeEntry(uint Id, uint Parent, string Name, int Mode)
{
    public byte[] Content { get; init; } = Array.Empty<byte>();
    public string Type { get; init; }
    public string Creator { get; init; }
    public int FinderFlags { get; init; }
    public bool IsFolder { get; init; }
    public uint FirstBlock { get; init; }
}
