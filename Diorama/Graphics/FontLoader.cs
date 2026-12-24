using System;
using System.IO;
using System.Linq;
using FontStashSharp;

namespace Diorama;

public static class FontLoader
{
    private static readonly string[] DefaultFontPaths =
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf"),
        "/System/Library/Fonts/Supplemental/Arial.ttf"
    };

    private static readonly string[] DefaultBoldFontPaths =
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arialbd.ttf"),
        "/System/Library/Fonts/Supplemental/Arial Bold.ttf"
    };

    public static GameFonts Load(GameFiles files, string fontFile, string boldFontFile)
    {
        FontSystem regular = fontFile is null ? LoadDefault() : Load(files, fontFile);
        FontSystem bold = boldFontFile is not null ? Load(files, boldFontFile) : fontFile is null ? LoadDefaultBold() : null;

        return new GameFonts(regular, bold);
    }

    public static string DescribeMissing(string fontFile) => $"The font '{fontFile}' doesn't exist in the game folder.";

    private static FontSystem Load(GameFiles files, string fontFile)
    {
        byte[] content = files.Read(fontFile)
            ?? throw new GameFileException(DescribeMissing(fontFile));

        return Load(content, fontFile);
    }

    public static FontSystem LoadDefault() => LoadDefault(DefaultFontPaths, "LiberationSans-Regular.ttf");

    private static FontSystem LoadDefaultBold() => LoadDefault(DefaultBoldFontPaths, "LiberationSans-Bold.ttf");

    private static FontSystem LoadDefault(string[] paths, string replacement)
    {
        if (paths.FirstOrDefault(File.Exists) is string path)
            return Load(File.ReadAllBytes(path), path);

        using Stream stream = typeof(FontLoader).Assembly.GetManifestResourceStream($"Fonts/{replacement}");
        var content = new byte[stream.Length];
        stream.ReadExactly(content);
        return Load(content, replacement);
    }

    private static FontSystem Load(byte[] content, string path)
    {
        var fontSystem = new FontSystem();

        try
        {
            fontSystem.AddFont(content);
            return fontSystem;
        }
        catch (Exception)
        {
            fontSystem.Dispose();
            throw new GameFileException($"The font '{Path.GetFileName(path)}' can't be read. Is it a real font file?");
        }
    }
}
