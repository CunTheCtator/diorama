using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama.Editor;

public sealed class GalleryImages
{
    private readonly GameFiles _files;
    private readonly AliasTable _aliases = new();
    private readonly Gallery _gallery;

    public IReadOnlyList<string> Files { get; }
    public IReadOnlySet<string> UnusedFiles { get; }
    public bool HasReadAllScripts { get; }
    public string State { get; }

    public GalleryImages(NovelFolder novel)
    {
        _files = new FolderGameFiles(novel.GameDirectory);

        foreach ((string name, string path) in novel.Aliases)
            _aliases.AddGlobal(name, path);

        Diorama.Script script = ReadScripts(novel, out bool hasReadAll);
        var everything = new GalleryConfig(true, Array.Empty<GalleryItem>(), Array.Empty<string>(), Array.Empty<GalleryItem>());
        _gallery = Gallery.Create(everything, script, novel.StartLabel, _files, _aliases);
        Files = _gallery.Images.Select(image => image.Name).ToArray();
        UnusedFiles = _gallery.UnusedImages.ToHashSet(StringComparer.OrdinalIgnoreCase);
        HasReadAllScripts = hasReadAll;
        State = string.Join('|', Files.Select(file => $"{file}:{File.GetLastWriteTimeUtc(Path.Combine(novel.GameDirectory, file)).Ticks}"));
    }

    public string FindFile(string name)
    {
        string path = Gallery.FindFile(_files, _aliases, name);
        return _files.Exists(path) ? _gallery.GetFile(path) : null;
    }

    public string GetName(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        return string.Equals(FindFile(name), file, StringComparison.OrdinalIgnoreCase) ? name : file;
    }

    private static Diorama.Script ReadScripts(NovelFolder novel, out bool hasReadAll)
    {
        var labels = new Dictionary<string, Label>();
        hasReadAll = true;

        foreach (NovelFile file in novel.Files.Where(file => file.IsScript))
        {
            try
            {
                foreach (Label label in Parser.Parse(file.Text, file.Name))
                    hasReadAll &= labels.TryAdd(label.Name, label);
            }
            catch (GameFileException)
            {
                hasReadAll = false;
            }
        }

        return new Diorama.Script(labels.Values);
    }
}
