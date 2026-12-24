using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public static class NovelRelease
{
    private const string GameCategory = "public.app-category.games";

    public static string GetDirectory(Novel novel) => Path.Combine(novel.Directory, "release");

    public static IReadOnlyList<string> Build(
        Novel novel,
        IReadOnlyCollection<ReleasePlatform> platforms,
        bool hasInstaller,
        Action<string> report,
        Action<ReleaseNotes> reportNotes)
    {
        string installerProgram = hasInstaller ? Installer.GetProgram() : null;

        report("Checking the novel...");
        using PreparedNovel prepared = PreparedNovel.Prepare(novel);

        if (prepared.Check() is { IsEmpty: false } notes)
            reportNotes(notes);

        IconPicture icon = novel.LoadIcon();
        var builtPaths = new List<string>();

        foreach (ReleasePlatform platform in platforms.Distinct().Order())
        {
            report($"Building for {platform}...");
            builtPaths.AddRange(platform switch
            {
                ReleasePlatform.Windows => BuildForWindows(prepared, icon, installerProgram, report),
                ReleasePlatform.Mac => BuildForMac(prepared, icon ?? IconPicture.LoadDefault()),
                _ => BuildForLinux(prepared, icon ?? IconPicture.LoadDefault())
            });
        }

        Directory.CreateDirectory(GetDirectory(novel));

        for (int index = 0; index < builtPaths.Count; index++)
        {
            string releasedPath = Path.Combine(GetDirectory(novel), Path.GetFileName(builtPaths[index]));
            File.Move(builtPaths[index], releasedPath, overwrite: true);
            builtPaths[index] = releasedPath;
        }

        builtPaths.Add(NoticesFile.Write(GetDirectory(novel)));

        return builtPaths;
    }

    private static IReadOnlyList<string> BuildForWindows(
        PreparedNovel prepared, IconPicture icon, string installerProgram, Action<string> report)
    {
        Novel novel = prepared.Novel;
        byte[] iconFile = icon is null ? PlayerTemplate.ReadIcon() : IconFile.Create(icon);
        byte[] program = PlayerTemplate.Load(ReleasePlatform.Windows).Single().Content;

        if (icon is not null)
            program = PlayerTemplate.ReplaceIcon(program, iconFile);

        string path = Path.Combine(prepared.BuildDirectory, novel.FileName + ".exe");
        File.WriteAllBytes(path, Pack(prepared, program));

        var content = new InstallerContent(novel.Config.Title, novel.FileName, novel.Config.Version, path, iconFile);
        var builtPaths = new List<string> { path };
        builtPaths.AddRange(WindowsFiles.Build(prepared.BuildDirectory, content));

        if (installerProgram is not null)
        {
            report("Building the installer...");
            builtPaths.Add(Installer.Build(installerProgram, content, prepared.BuildDirectory));
        }

        return builtPaths;
    }

    private static IReadOnlyList<string> BuildForMac(PreparedNovel prepared, IconPicture icon)
    {
        Novel novel = prepared.Novel;
        var bundle = new MacBundle(
            novel.FileName, GetIdentifier(novel), novel.Config.Version, GameCategory);
        IReadOnlyList<PackedFile> files = bundle.Create(
            PlayerTemplate.Load(ReleasePlatform.Mac),
            icon,
            new PackedFile(PackedGameFiles.MacFileName, Pack(prepared, Array.Empty<byte>()))
        );

        return MacFiles.Build(prepared.BuildDirectory, bundle, files, icon, novel.CreateInstallPicture());
    }

    private static IReadOnlyList<string> BuildForLinux(PreparedNovel prepared, IconPicture icon)
    {
        Novel novel = prepared.Novel;
        byte[] program = PlayerTemplate.Load(ReleasePlatform.Linux).Single().Content;
        var app = new LinuxApp(
            GetIdentifier(novel).Replace('.', '-'),
            novel.Config.Title,
            novel.Config.Version,
            "Game",
            "A visual novel made with Diorama.",
            LinuxApp.PlayerDependencies
        );

        return app.Build(prepared.BuildDirectory, novel.FileName, Pack(prepared, program), icon);
    }

    private static string GetIdentifier(Novel novel) => AppIdentifier.Create("diorama.novel", novel.Config.Title);

    private static byte[] Pack(PreparedNovel prepared, byte[] program)
    {
        return PackedGameFiles.Pack(prepared.Novel.GameDirectory, prepared.PluginPath, program);
    }
}
