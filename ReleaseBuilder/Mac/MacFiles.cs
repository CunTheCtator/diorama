using System.Collections.Generic;
using System.IO;

namespace Diorama.ReleaseBuilder;

public static class MacFiles
{
    public static IReadOnlyList<string> Build(
        string directory, MacBundle bundle, IReadOnlyList<PackedFile> app, IconPicture icon, InstallPicture picture)
    {
        string path = Path.Combine(directory, bundle.Name + " Mac");
        MacDiskImage.Write(path + ".dmg", bundle.Name, app, icon, picture);
        MacPackage.Write(path + ".pkg", bundle, app);
        ArchiveFile.WriteZip(path + ".zip", app);

        return new[] { path + ".dmg", path + ".pkg", path + ".zip" };
    }
}
