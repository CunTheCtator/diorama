using System;
using System.Collections.Generic;

namespace Diorama.ReleaseBuilder;

public sealed record DiskContent(long Size, IReadOnlyList<DiskPart> Parts)
{
    public byte[] Read(long offset, int length)
    {
        var content = new byte[length];

        foreach (DiskPart part in Parts)
        {
            long start = Math.Max(part.Offset, offset);
            long end = Math.Min(part.End, offset + length);

            if (start < end)
                part.Content.AsSpan((int)(start - part.Offset), (int)(end - start)).CopyTo(content.AsSpan((int)(start - offset)));
        }

        return content;
    }
}
