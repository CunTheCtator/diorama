using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class GalleryProgress
{
    private const int MaxLockedInPreview = 2;

    public SortedSet<string> Images { get; init; } = new();
    public SortedSet<string> Endings { get; init; } = new();

    public static GalleryProgress ForPreview(Gallery gallery, bool showsEndings, int page)
    {
        IReadOnlyList<GalleryItem> items = showsEndings ? gallery.Endings : gallery.Images;
        int itemsPerPage = showsEndings ? GalleryScreen.EndingsPerPage : GalleryScreen.ImagesPerPage;
        GalleryItem[] shown = items.Skip(page * itemsPerPage).Take(itemsPerPage).ToArray();
        IEnumerable<string> unlocked = items.Except(shown.TakeLast(CountLockedInPreview(shown.Length))).Select(item => item.Name);

        return showsEndings
            ? new GalleryProgress { Endings = new SortedSet<string>(unlocked) }
            : new GalleryProgress { Images = new SortedSet<string>(unlocked) };
    }

    public static int CountLockedInPreview(int shownCount) => Math.Clamp(shownCount - 1, 0, MaxLockedInPreview);

    public GalleryProgress WithFiles(Func<string, string> findFile)
    {
        return new GalleryProgress { Images = new SortedSet<string>(Images.Select(findFile)), Endings = Endings };
    }
}
