using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Diorama.ReleaseBuilder;

public static class MacDiskImage
{
    private const string PictureFolder = ".background";
    private const string PictureName = "background.tiff";
    private const string ApplicationsName = "Applications";

    public static void Write(string path, string name, IReadOnlyList<PackedFile> app, IconPicture icon, InstallPicture picture)
    {
        var volume = new MacVolume(name, DateTime.UtcNow);
        uint folder = volume.AddFolder(MacVolume.Root, PictureFolder);
        uint file = volume.AddFile(folder, PictureName, picture.Create(name));
        byte[] alias = FileAlias.Create(volume, name, (folder, PictureFolder), (file, PictureName));
        string appName = app[0].Path.Split('/').First();

        volume.AddFile(MacVolume.Root, ".DS_Store", FinderLayout.Create(alias, new Dictionary<string, Point>
        {
            [appName] = InstallPicture.AppPosition,
            [ApplicationsName] = InstallPicture.ApplicationsPosition
        }));
        volume.AddFile(MacVolume.Root, ".VolumeIcon.icns", MacIcon.Create(icon));
        volume.AddLink(MacVolume.Root, ApplicationsName, "/Applications");
        volume.AddFiles(app);
        DiskImageFile.Write(path, volume.Create());
    }
}
