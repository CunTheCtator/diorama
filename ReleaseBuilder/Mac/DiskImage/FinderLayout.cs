using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Diorama.ReleaseBuilder;

public static class FinderLayout
{
    private const int NodeOffset = 0x1000;
    private const int NodeSize = 0x1000;
    private const int TableOffset = 0x2000;
    private const int TableSize = 0x800;
    private const int HeaderOffset = 0x20;
    private const int HeaderSize = 0x20;
    private const int SizeCount = 32;
    private const int EntryCount = 256;

    private static readonly Rectangle Window = new(400, 200, InstallPicture.Size.X, InstallPicture.Size.Y);

    public static byte[] Create(byte[] pictureAlias, IReadOnlyDictionary<string, Point> icons)
    {
        var records = new List<(string Name, string Key, byte[] Content)>
        {
            (".", "bwsp", CreateBlob(CreateWindowSettings())),
            (".", "icvp", CreateBlob(CreateIconSettings(pictureAlias))),
            (".", "vSrn", new BigEndianWriter().Ascii("long").Int(1).ToArray())
        };

        records.AddRange(icons
            .Select(icon => (MacFileName.Decompose(icon.Key), "Iloc", CreateBlob(CreatePosition(icon.Value))))
            .OrderBy(icon => icon.Item1, StringComparer.OrdinalIgnoreCase));
        return CreateFile(records);
    }

    private static byte[] CreateWindowSettings() => BinaryPropertyList.Create(new Dictionary<string, object>
    {
        ["WindowBounds"] = $"{{{{{Window.X}, {Window.Y}}}, {{{Window.Width}, {Window.Height}}}}}",
        ["ContainerShowSidebar"] = false,
        ["ShowSidebar"] = false,
        ["ShowStatusBar"] = false,
        ["ShowTabView"] = false,
        ["ShowToolbar"] = false
    });

    private static byte[] CreateIconSettings(byte[] pictureAlias) => BinaryPropertyList.Create(new Dictionary<string, object>
    {
        ["viewOptionsVersion"] = 1,
        ["backgroundType"] = 2,
        ["backgroundImageAlias"] = pictureAlias,
        ["backgroundColorRed"] = 1.0,
        ["backgroundColorGreen"] = 1.0,
        ["backgroundColorBlue"] = 1.0,
        ["arrangeBy"] = "none",
        ["iconSize"] = (double)InstallPicture.IconSize,
        ["textSize"] = 13.0,
        ["gridSpacing"] = 100.0,
        ["gridOffsetX"] = 0.0,
        ["gridOffsetY"] = 0.0,
        ["labelOnBottom"] = true,
        ["showIconPreview"] = true,
        ["showItemInfo"] = false
    });

    private static byte[] CreatePosition(Point center)
    {
        return new BigEndianWriter().Int((uint)center.X).Int((uint)center.Y).Int(0xFFFFFFFF).Int(0xFFFF0000).ToArray();
    }

    private static byte[] CreateBlob(byte[] content)
    {
        return new BigEndianWriter().Ascii("blob").Int((uint)content.Length).Bytes(content).ToArray();
    }

    private static byte[] CreateFile(IReadOnlyList<(string Name, string Key, byte[] Content)> records)
    {
        BigEndianWriter node = new BigEndianWriter().Int(0).Int((uint)records.Count);

        foreach ((string name, string key, byte[] content) in records)
            node.Int((uint)name.Length).Utf16(name).Ascii(key).Bytes(content);

        BigEndianWriter table = new BigEndianWriter()
            .Int(3)
            .Int(0)
            .Int(GetAddress(TableOffset, TableSize))
            .Int(GetAddress(HeaderOffset, HeaderSize))
            .Int(GetAddress(NodeOffset, NodeSize))
            .Zeros((EntryCount - 3) * 4)
            .Int(1)
            .Byte(4)
            .Ascii("DSDB")
            .Int(1);
        WriteFreeBlocks(table);

        return new BigEndianWriter()
            .Int(1)
            .Ascii("Bud1")
            .Int(TableOffset)
            .Int(TableSize)
            .Int(TableOffset)
            .PadTo(4 + HeaderOffset)
            .Int(2)
            .Int(0)
            .Int((uint)records.Count)
            .Int(1)
            .Int(NodeSize)
            .PadTo(4 + NodeOffset)
            .Bytes(node.PadTo(NodeSize).ToArray())
            .Bytes(table.PadTo(TableSize).ToArray())
            .ToArray();
    }

    private static uint GetAddress(int offset, int size) => (uint)(offset | (int)Math.Log2(size));

    private static void WriteFreeBlocks(BigEndianWriter writer)
    {
        var freeBlocks = new Dictionary<int, uint[]>
        {
            [11] = new uint[] { 0x800, TableOffset + TableSize },
            [12] = new uint[] { 0x3000 }
        };

        for (int power = 0; power < SizeCount; power++)
        {
            uint[] offsets = freeBlocks.GetValueOrDefault(power)
                ?? (power is >= 6 and <= 10 or >= 14 and <= 30 ? new[] { 1u << power } : Array.Empty<uint>());
            writer.Int((uint)offsets.Length);

            foreach (uint offset in offsets)
                writer.Int(offset);
        }
    }
}
