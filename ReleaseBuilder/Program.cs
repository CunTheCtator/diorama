using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diorama;
using Diorama.ReleaseBuilder;

const string InstallerOption = "--installer";
const string EditorOption = "--editor";

LinuxEncryption.Prepare();

if (PreparedNovel.TryPlay())
    return Environment.ExitCode;

var platformOptions = Enum.GetValues<ReleasePlatform>().ToDictionary(platform => $"--{platform.ToString().ToLowerInvariant()}");
ReleasePlatform[] chosen = args.Where(platformOptions.ContainsKey).Select(option => platformOptions[option]).ToArray();
ReleasePlatform[] platforms = chosen.Length > 0 ? chosen : Enum.GetValues<ReleasePlatform>();
string[] paths = args.Where(argument => argument is not (InstallerOption or EditorOption) && !platformOptions.ContainsKey(argument)).ToArray();
bool isEditor = args.Contains(EditorOption);
bool hasInstaller = args.Contains(InstallerOption);
bool isInstallerPossible = platforms.Contains(ReleasePlatform.Windows);

if (paths.Length != (isEditor ? 0 : 1) || hasInstaller && !isInstallerPossible)
{
    Console.WriteLine($"A novel: dotnet run --project ReleaseBuilder -- TestNovel [{string.Join("] [", platformOptions.Keys)}] [{InstallerOption}]");
    Console.WriteLine($"Without a platform it is built for all of them; {InstallerOption} adds a Setup.exe for Windows.");
    Console.WriteLine($"The editor: dotnet run --project ReleaseBuilder -- {EditorOption} [{string.Join("] [", platformOptions.Keys)}] [{InstallerOption}]");
    return 1;
}

try
{
    IReadOnlyList<string> builtPaths = isEditor
        ? EditorPackage.Build(platforms, hasInstaller, Console.WriteLine)
        : NovelRelease.Build(
            Novel.Load(paths[0]),
            platforms,
            hasInstaller,
            Console.WriteLine,
            PrintNotes);

    Console.WriteLine();
    Console.WriteLine("Ready:");

    foreach (string path in builtPaths)
        Console.WriteLine($"  {path}");

    return 0;
}
catch (Exception exception) when (exception is ReleaseException or GameFileException or IOException or UnauthorizedAccessException)
{
    Console.WriteLine();
    Console.WriteLine(exception.Message);
    Console.WriteLine("Nothing was released.");
    return 1;
}

static void PrintNotes(ReleaseNotes notes)
{
    if (notes.UnusedImages.Count > 0)
        Console.WriteLine($"No script shows these images, so players can never unlock them in the gallery ({GalleryConfig.FileName} can hide them):");

    foreach (string image in notes.UnusedImages)
        Console.WriteLine($"  {image}");

    if (notes.UnusedLabels.Count > 0)
        Console.WriteLine($"Nothing jumps to these labels, so players never reach them: {string.Join(", ", notes.UnusedLabels)}");
}
