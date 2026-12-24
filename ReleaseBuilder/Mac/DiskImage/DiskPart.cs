namespace Diorama.ReleaseBuilder;

public sealed record DiskPart(long Offset, byte[] Content)
{
    public long End => Offset + Content.Length;
}
