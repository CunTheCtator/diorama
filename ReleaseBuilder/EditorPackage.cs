using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public static class EditorPackage
{
    private const string Name = "Diorama Editor";
    private const string Version = "1.0.0";
    private const string DeveloperCategory = "public.app-category.developer-tools";

    private static readonly MacBundle Bundle = new(Name, "diorama.editor", Version, DeveloperCategory);

    private static readonly LinuxApp LinuxApp = new(
        "diorama-editor", Name, Version, "Development", "The editor for visual novels made with Diorama.", LinuxApp.EditorDependencies);

    public static IReadOnlyList<string> Build(
        IReadOnlyCollection<ReleasePlatform> platforms, bool hasInstaller, Action<string> report)
    {
        string installerProgram = hasInstaller ? Installer.GetProgram() : null;

        if (Publisher.SourceDirectory is null)
            throw new ReleaseException("The editor can only be packaged from its source code.");

        string releaseDirectory = Path.Combine(Publisher.SourceDirectory, "release");
        string playersDirectory = Path.Combine(Publisher.SourceDirectory, "Player", "bin", "template");
        Directory.CreateDirectory(releaseDirectory);
        Directory.CreateDirectory(playersDirectory);

        foreach (ReleasePlatform platform in Enum.GetValues<ReleasePlatform>())
        {
            report($"Building the player for {platform}...");
            ArchiveFile.WriteZip(
                Path.Combine(playersDirectory, PlayerTemplate.GetFileName(platform)), Publisher.PublishPlayer(platform));
        }

        var builtPaths = new List<string>();

        foreach (ReleasePlatform platform in platforms.Distinct().Order())
        {
            report($"Building the editor for {platform}...");
            builtPaths.AddRange(Build(platform, Publisher.PublishEditor(platform, playersDirectory), releaseDirectory));

            if (platform == ReleasePlatform.Windows && hasInstaller)
            {
                report("Building the installer...");
                builtPaths.Add(BuildInstaller(installerProgram, releaseDirectory));
            }
        }

        builtPaths.Add(NoticesFile.Write(releaseDirectory));

        return builtPaths;
    }

    private static string BuildInstaller(string program, string releaseDirectory)
    {
        string buildDirectory = Directory.CreateTempSubdirectory("Diorama").FullName;

        try
        {
            InstallerContent content = CreateContent(releaseDirectory);
            string setupPath = Path.Combine(releaseDirectory, content.SetupFileName);
            File.Move(Installer.Build(program, content, buildDirectory), setupPath, overwrite: true);
            return setupPath;
        }
        finally
        {
            Directory.Delete(buildDirectory, recursive: true);
        }
    }

    private static InstallerContent CreateContent(string directory) =>
        new(Name, Name, Version, Path.Combine(directory, Name + ".exe"), PlayerTemplate.ReadIcon());

    private static IEnumerable<string> Build(ReleasePlatform platform, IReadOnlyList<PackedFile> files, string directory)
    {
        if (platform == ReleasePlatform.Windows)
        {
            InstallerContent content = CreateContent(directory);
            File.WriteAllBytes(content.ExePath, files.Single().Content);
            yield return content.ExePath;

            foreach (string path in WindowsFiles.Build(directory, content))
                yield return path;
        }
        else if (platform == ReleasePlatform.Linux)
        {
            foreach (string path in LinuxApp.Build(directory, Name, files.Single().Content, IconPicture.LoadDefault()))
                yield return path;
        }
        else
        {
            IconPicture icon = IconPicture.LoadDefault();
            IReadOnlyList<PackedFile> bundle = Bundle.Create(files, icon);

            foreach (string path in MacFiles.Build(directory, Bundle, bundle, icon, InstallPicture.Default))
                yield return path;

            if (!OperatingSystem.IsMacOS())
                yield break;

            string bundlePath = Path.Combine(directory, Name + ".app");

            if (Directory.Exists(bundlePath))
                Directory.Delete(bundlePath, recursive: true);

            ArchiveFile.WriteFolder(directory, bundle);
            yield return bundlePath;
        }
    }
}
