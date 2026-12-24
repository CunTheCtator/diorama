using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama;

public sealed class Gallery
{
    private const string Extension = ".png";

    private static readonly string[] Directories = { "images/backgrounds", "images/cgs" };

    private readonly Dictionary<string, string> _files = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<GalleryItem> Images { get; private init; } = Array.Empty<GalleryItem>();
    public IReadOnlyList<GalleryItem> Endings { get; private init; } = Array.Empty<GalleryItem>();
    public IReadOnlyList<string> UnusedImages { get; private init; } = Array.Empty<string>();

    public bool IsEmpty => Images.Count == 0 && Endings.Count == 0;

    private Gallery(IEnumerable<string> files)
    {
        foreach (string file in files)
            _files.TryAdd(file, file);
    }

    public static Gallery Create(GalleryConfig config, Script script, string startLabel, GameFiles files, AliasTable aliases)
    {
        AliasTable globalAliases = aliases.CopyGlobal();
        string[] imageFiles = Directories.SelectMany(directory => FindImages(files, directory)).ToArray();
        var gallery = new Gallery(imageFiles);

        if (!config.IsEnabled)
            return gallery;

        string[] GetFiles(IEnumerable<string> paths) => paths.Where(files.Exists).Select(gallery.GetFile).ToArray();
        string[] GetNamed(IEnumerable<string> names) => GetFiles(names.Select(name => FindFile(files, globalAliases, name)));

        string[] shown = GetFiles(ShownImageFinder.Find(script, startLabel, files, globalAliases));
        string[] hidden = GetNamed(config.Hidden);
        var titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (GalleryItem image in config.Images)
        {
            foreach (string file in GetNamed(new[] { image.Name }))
                titles.TryAdd(file, image.Title);
        }

        string[] images = GetNamed(config.Images.Select(image => image.Name))
            .Concat(shown)
            .Concat(imageFiles)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Except(hidden, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new Gallery(imageFiles)
        {
            Images = images.Select(file => new GalleryItem(file, titles.GetValueOrDefault(file))).ToArray(),
            Endings = config.Endings,
            UnusedImages = images.Except(shown, StringComparer.OrdinalIgnoreCase).ToArray()
        };
    }

    public static string FindFile(GameFiles files, AliasTable aliases, string name)
    {
        string path = BackgroundImages.Find(files, aliases, name);
        return !files.Exists(path) && files.Exists(name) ? name : path;
    }

    public string GetFile(string path)
    {
        string file = GameFiles.Normalize(path);
        return _files.GetValueOrDefault(file, file);
    }

    private static IEnumerable<string> FindImages(GameFiles files, string directory)
    {
        return files.GetFiles(directory, Extension, isRecursive: true)
            .Select(GameFiles.Normalize)
            .Where(file => !Path.GetFileName(file).StartsWith('.'))
            .Order(StringComparer.OrdinalIgnoreCase);
    }
}
