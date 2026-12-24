using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama.Editor;

public sealed class ConfigChoices
{
    private static readonly string[] FontExtensions = { ".ttf", ".otf" };

    public IReadOnlyList<string> Labels { get; }
    public IReadOnlyList<string> Backgrounds { get; }
    public IReadOnlyList<string> Pictures { get; }
    public IReadOnlyList<string> InterfaceImages { get; }
    public IReadOnlyList<string> Music { get; }
    public IReadOnlyList<string> Fonts { get; }

    public ConfigChoices(NovelFolder novel)
    {
        IReadOnlyList<NovelImage> images = new ImageLibrary(novel.GameDirectory).GetImages();
        IReadOnlyDictionary<string, string> aliases = novel.Aliases;
        string pictureDirectory = Path.Combine(novel.GameDirectory, "images");
        string[] imageAliases = FindAliases(aliases, path => Path.GetExtension(path) == ".png");

        Labels = new Suggestions(novel).Labels;
        Backgrounds = images
            .Where(image => image.Kind is ImageKind.Background or ImageKind.Illustration)
            .Select(image => image.Name)
            .Concat(imageAliases)
            .Distinct()
            .ToArray();
        Pictures = images
            .Where(image => Path.GetDirectoryName(image.Path) == pictureDirectory)
            .Select(image => image.Name)
            .Concat(imageAliases)
            .Distinct()
            .ToArray();
        InterfaceImages = images
            .Where(image => image.Kind == ImageKind.Interface)
            .Select(image => image.Name)
            .Concat(imageAliases)
            .Distinct()
            .ToArray();
        Music = new SoundLibrary(novel.GameDirectory).GetSounds()
            .Where(sound => sound.Kind == SoundKind.Music)
            .Select(sound => sound.Name)
            .Concat(FindAliases(aliases, path => SoundFile.Extensions.Contains(Path.GetExtension(path))))
            .Distinct()
            .ToArray();
        Fonts = Directory.GetFiles(novel.GameDirectory, "*", SearchOption.AllDirectories)
            .Where(path => FontExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
            .Select(path => Path.GetRelativePath(novel.GameDirectory, path).Replace('\\', '/'))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string[] FindAliases(IReadOnlyDictionary<string, string> aliases, Func<string, bool> isWanted)
    {
        return aliases.Where(alias => isWanted(alias.Value)).Select(alias => alias.Key).ToArray();
    }
}
