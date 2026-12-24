using System;
using System.IO;

namespace Diorama.ReleaseBuilder;

public static class AppImageFile
{
    private const string ProgramName = "AppRun";
    private const int IconSize = 256;

    public static void Write(string path, LinuxApp app, byte[] program, IconPicture icon)
    {
        byte[] iconImage = PngFile.Create(icon.GetPixels(IconSize), IconSize);

        using (FileStream stream = File.Create(path))
        {
            stream.Write(EmbeddedFile.Read("AppImageRuntime"));
            SquashImage.Write(
                stream,
                new[]
                {
                    new PackedFile(ProgramName, program, IsProgram: true),
                    new PackedFile(app.Id + ".desktop", app.CreateMenuEntry(ProgramName)),
                    new PackedFile(app.Id + ".png", iconImage),
                    new PackedFile(".DirIcon", iconImage)
                },
                DateTime.UtcNow
            );
        }

        ArchiveFile.MakeRunnable(path);
    }
}
