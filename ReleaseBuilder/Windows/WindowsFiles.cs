using System.Collections.Generic;
using System.IO;

namespace Diorama.ReleaseBuilder;

public static class WindowsFiles
{
    public static IReadOnlyList<string> Build(string directory, InstallerContent content)
    {
        string path = Path.Combine(directory, content.FileName + " Windows");
        byte[] program = File.ReadAllBytes(content.ExePath);

        ArchiveFile.WriteZip(path + ".zip", new[] { new PackedFile($"{content.FileName}/{content.FileName}.exe", program, IsProgram: true) });
        InstallerPackage.Write(path + ".msi", content, program);

        return new[] { path + ".zip", path + ".msi" };
    }
}
