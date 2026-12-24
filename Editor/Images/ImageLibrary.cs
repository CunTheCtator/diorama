using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Media.Imaging;

namespace Diorama.Editor;

public sealed class ImageLibrary
{
    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private readonly string _gameDirectory;

    public ImageLibrary(string gameDirectory)
    {
        _gameDirectory = gameDirectory;
    }

    public IReadOnlyList<NovelImage> GetImages()
    {
        return Directory.GetFiles(_gameDirectory, "*.png", SearchOption.AllDirectories)
            .Select(Describe)
            .OrderBy(image => image.Kind)
            .ThenBy(image => image.Character, StringComparer.OrdinalIgnoreCase)
            .ThenBy(image => image.Layer)
            .ThenBy(image => image.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public string GetPath(ImageKind kind, string character, string name, CharacterLayer layer = CharacterLayer.Whole)
    {
        string directory = kind switch
        {
            ImageKind.Background => Path.Combine("images", "backgrounds"),
            ImageKind.Character => Path.Combine("images", "characters", character, GetLayerDirectory(layer)),
            ImageKind.Illustration => Path.Combine("images", "cgs"),
            ImageKind.Mask => Path.Combine("images", "masks"),
            ImageKind.Interface => Path.Combine("images", "interface"),
            _ => "images"
        };

        return Path.Combine(_gameDirectory, directory, name + ".png");
    }

    public PixelSize? FindLayerSize(string character, string exceptPath)
    {
        NovelImage other = GetImages().FirstOrDefault(image =>
            image.Character == character && image.Layer != CharacterLayer.Whole && Path.GetFullPath(image.Path) != Path.GetFullPath(exceptPath));

        if (other is null)
            return null;

        try
        {
            using var bitmap = new Bitmap(other.Path);
            return bitmap.PixelSize;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static void Import(byte[] content, string path)
    {
        string temporaryPath = path + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(path));

        if (content.AsSpan().StartsWith(PngSignature))
        {
            File.WriteAllBytes(temporaryPath, content);
        }
        else
        {
            using var stream = new MemoryStream(content);
            using var bitmap = new Bitmap(stream);
            using FileStream output = File.Create(temporaryPath);
            bitmap.Save(output, new PngBitmapEncoderOptions());
        }

        File.Move(temporaryPath, path, overwrite: true);
    }

    private static string GetLayerDirectory(CharacterLayer layer) => layer switch
    {
        CharacterLayer.Outfit => CharacterImages.Outfits,
        CharacterLayer.Face => CharacterImages.Faces,
        CharacterLayer.Item => CharacterImages.Items,
        _ => ""
    };

    private NovelImage Describe(string path)
    {
        string[] parts = Path.GetRelativePath(_gameDirectory, path).Split('/', '\\');

        return parts switch
        {
            ["images", "backgrounds", _] => new NovelImage(path, ImageKind.Background),
            ["images", "cgs", _] => new NovelImage(path, ImageKind.Illustration),
            ["images", "masks", _] => new NovelImage(path, ImageKind.Mask),
            ["images", "interface", _] => new NovelImage(path, ImageKind.Interface),
            ["images", "characters", string character, CharacterImages.Outfits, _] =>
                new NovelImage(path, ImageKind.Character, character, CharacterLayer.Outfit),
            ["images", "characters", string character, CharacterImages.Faces, _] =>
                new NovelImage(path, ImageKind.Character, character, CharacterLayer.Face),
            ["images", "characters", string character, CharacterImages.Items, _] =>
                new NovelImage(path, ImageKind.Character, character, CharacterLayer.Item),
            ["images", "characters", string character, CharacterImages.Body + ".png"] when Directory.Exists(Path.Combine(Path.GetDirectoryName(path), CharacterImages.Faces)) =>
                new NovelImage(path, ImageKind.Character, character, CharacterLayer.Body),
            ["images", "characters", string character, _] => new NovelImage(path, ImageKind.Character, character),
            _ => new NovelImage(path, ImageKind.Other)
        };
    }
}
