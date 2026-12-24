using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record GalleryConfig(
    bool IsEnabled,
    IReadOnlyList<GalleryItem> Images,
    IReadOnlyList<string> Hidden,
    IReadOnlyList<GalleryItem> Endings)
{
    public const string FileName = "gallery.cdio";

    public static GalleryConfig Load(GameFiles files)
    {
        return From(SettingsFile.Parse(files.ReadLines(FileName) ?? Array.Empty<string>(), FileName));
    }

    public static GalleryConfig From(SettingsFile file)
    {
        file.Root.CheckKeys("enabled");
        file.CheckBlocks("images", "hidden", "endings");

        SettingsBlock hidden = file.GetBlock("hidden");

        return new GalleryConfig(
            file.Root.GetBool("enabled", true),
            GetItems(file.GetBlock("images")).Select(image => image.Title == "" ? image with { Title = null } : image).ToArray(),
            hidden.Entries.Keys.Where(name => hidden.GetBool(name, false)).ToArray(),
            GetItems(file.GetBlock("endings"))
        );
    }

    private static IReadOnlyList<GalleryItem> GetItems(SettingsBlock block)
    {
        return block.Entries.Select(entry => new GalleryItem(entry.Key, entry.Value.Value)).ToArray();
    }
}
