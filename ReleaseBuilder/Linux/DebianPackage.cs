using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class DebianPackage
{
    private static readonly int[] IconSizes = { 64, 128, 256 };

    public static void Write(string path, LinuxApp app, byte[] program, IconPicture icon)
    {
        string programPath = $"opt/{app.Id}/{app.Id}";
        var files = new List<PackedFile>
        {
            new(programPath, program, IsProgram: true),
            new($"usr/share/applications/{app.Id}.desktop", app.CreateMenuEntry("/" + programPath))
        };

        files.AddRange(IconSizes.Select(size => new PackedFile(
            $"usr/share/icons/hicolor/{size}x{size}/apps/{app.Id}.png", PngFile.Create(icon.GetPixels(size), size))));

        using FileStream stream = File.Create(path);
        stream.Write("!<arch>\n"u8);
        WriteMember(stream, "debian-binary", "2.0\n"u8.ToArray());
        WriteMember(stream, "control.tar.gz", ArchiveFile.CreateSystemTar(new[] { new PackedFile("control", CreateControl(app, files)) }));
        WriteMember(stream, "data.tar.gz", ArchiveFile.CreateSystemTar(files));
    }

    private static byte[] CreateControl(LinuxApp app, IReadOnlyList<PackedFile> files)
    {
        long size = files.Sum(file => (file.Content.Length + 1023L) / 1024);

        return Encoding.UTF8.GetBytes($"""
            Package: {app.Id}
            Version: {GetVersion(app.Version)}
            Architecture: amd64
            Maintainer: Diorama
            Installed-Size: {size.ToString(CultureInfo.InvariantCulture)}
            Depends: {string.Join(", ", app.Dependencies)}
            Priority: optional
            Description: {app.Title}
             {app.Description}

            """.Replace("\r\n", "\n"));
    }

    private static string GetVersion(string version)
    {
        string allowed = string.Concat(version.Where(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '+' or '~'));

        return allowed.Length > 0 && char.IsAsciiDigit(allowed[0]) ? allowed : "0" + allowed;
    }

    private static void WriteMember(Stream stream, string name, byte[] content)
    {
        string date = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        string length = content.Length.ToString(CultureInfo.InvariantCulture);

        stream.Write(Encoding.ASCII.GetBytes($"{name,-16}{date,-12}{0,-6}{0,-6}{100644,-8}{length,-10}`\n"));
        stream.Write(content);

        if (content.Length % 2 == 1)
            stream.WriteByte((byte)'\n');
    }
}
