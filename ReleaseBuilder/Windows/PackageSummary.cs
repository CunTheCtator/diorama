using System;
using System.Collections.Generic;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class PackageSummary
{
    private const int CodePage = 65001;
    private const int ShortType = 2;
    private const int NumberType = 3;
    private const int TextType = 30;
    private const int TimeType = 64;
    private const int HeaderSize = 48;
    private const int WindowsInstallerVersion = 200;
    private const int CompressedSource = 2;
    private const int ReadOnlyRecommended = 2;

    private static readonly Guid Format = new("F29F85E0-4FF9-1068-AB91-08002B27B3D9");

    public static byte[] Create(string title, string maker)
    {
        DateTime time = DateTime.UtcNow;
        var values = new (int Id, byte[] Content)[]
        {
            (1, CreateShort(CodePage)),
            (2, CreateText("Installation Database")),
            (3, CreateText(title)),
            (4, CreateText(maker)),
            (5, CreateText("Installer")),
            (6, CreateText($"Installs {title}.")),
            (7, CreateText("x64;1033")),
            (9, CreateText(Guid.NewGuid().ToString("B").ToUpperInvariant())),
            (12, CreateTime(time)),
            (13, CreateTime(time)),
            (14, CreateNumber(WindowsInstallerVersion)),
            (15, CreateNumber(CompressedSource)),
            (18, CreateText("Diorama")),
            (19, CreateNumber(ReadOnlyRecommended))
        };

        byte[] section = CreateSection(values);

        return new LittleEndianWriter()
            .Short(0xFFFE).Short(0).Int(0x00020006)
            .Bytes(Guid.Empty.ToByteArray())
            .Int(1)
            .Bytes(Format.ToByteArray())
            .Int(HeaderSize)
            .Bytes(section)
            .ToArray();
    }

    private static byte[] CreateSection(IReadOnlyList<(int Id, byte[] Content)> values)
    {
        int offset = 8 + values.Count * 8;
        var list = new LittleEndianWriter();
        var contents = new LittleEndianWriter();

        foreach ((int id, byte[] content) in values)
        {
            list.Int((uint)id).Int((uint)(offset + contents.Length));
            contents.Bytes(content);
        }

        return new LittleEndianWriter()
            .Int((uint)(offset + contents.Length)).Int((uint)values.Count)
            .Bytes(list.ToArray()).Bytes(contents.ToArray())
            .ToArray();
    }

    private static byte[] CreateShort(int value) => new LittleEndianWriter().Int(ShortType).Short(value).Short(0).ToArray();

    private static byte[] CreateNumber(int value) => new LittleEndianWriter().Int(NumberType).Int((uint)value).ToArray();

    private static byte[] CreateTime(DateTime value) => new LittleEndianWriter().Int(TimeType).Long(value.ToFileTimeUtc()).ToArray();

    private static byte[] CreateText(string value)
    {
        byte[] text = Encoding.UTF8.GetBytes(value + "\0");

        return new LittleEndianWriter()
            .Int(TextType).Int((uint)text.Length)
            .Bytes(text).Bytes(new byte[(4 - text.Length % 4) % 4])
            .ToArray();
    }
}
