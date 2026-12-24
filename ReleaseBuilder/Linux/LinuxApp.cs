using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Diorama.ReleaseBuilder;

public sealed record LinuxApp(
    string Id, string Title, string Version, string Category, string Description, IReadOnlyList<string> Dependencies)
{
    public static readonly IReadOnlyList<string> PlayerDependencies = new[]
    {
        "libc6", "libgcc-s1", "libstdc++6", "libgl1", "libx11-6", "libxext6"
    };

    public static readonly IReadOnlyList<string> EditorDependencies = PlayerDependencies.Concat(new[]
    {
        "libice6", "libsm6", "libfontconfig1", "libssl3t64 | libssl3 | libssl4 | libssl1.1"
    }).ToArray();

    public IReadOnlyList<string> Build(string directory, string name, byte[] program, IconPicture icon)
    {
        string path = Path.Combine(directory, name + " Linux");
        ArchiveFile.WriteTar(path + ".tar.gz", new[] { new PackedFile($"{name}/{name}", program, IsProgram: true) });
        DebianPackage.Write(path + ".deb", this, program, icon);
        AppImageFile.Write(path + ".AppImage", this, program, icon);

        return new[] { path + ".AppImage", path + ".deb", path + ".tar.gz" };
    }

    public byte[] CreateMenuEntry(string programPath) => Encoding.UTF8.GetBytes($"""
        [Desktop Entry]
        Type=Application
        Name={Title.Replace("\\", "\\\\")}
        Exec={programPath}
        Icon={Id}
        Categories={Category};
        Terminal=false
        StartupWMClass={Path.GetFileName(programPath)}

        """.Replace("\r\n", "\n"));
}
