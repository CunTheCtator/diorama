using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public static class Publisher
{
    private const string PlayerProgram = "DioramaPlayer";
    private const string EditorProgram = "DioramaEditor";

    public static string SourceDirectory { get; } = FindSourceDirectory();

    public static bool IsProgram(string fileName) => Path.GetFileNameWithoutExtension(fileName) is PlayerProgram or EditorProgram;

    public static IReadOnlyList<PackedFile> PublishPlayer(ReleasePlatform platform)
    {
        if (SourceDirectory is null)
            throw new ReleaseException("The player that novels are built from is missing.");

        return Publish("Player", platform);
    }

    public static IReadOnlyList<PackedFile> PublishEditor(ReleasePlatform platform, string playersDirectory)
    {
        string compression = platform == ReleasePlatform.Windows ? "true" : "false";
        return Publish("Editor", platform, $"-p:PlayersDirectory={playersDirectory}", $"-p:EnableCompressionInSingleFile={compression}");
    }

    private static IReadOnlyList<PackedFile> Publish(string project, ReleasePlatform platform, params string[] options)
    {
        string directory = Path.Combine(SourceDirectory, project, "bin", "package", platform.ToString());

        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);

        bool hasLibrariesInside = platform != ReleasePlatform.Mac;
        string[] arguments =
        {
            "publish", Path.Combine(SourceDirectory, project), "-c", "Release", "-r", GetRuntime(platform), "--self-contained", "true",
            "-p:DebugType=none", "-p:PublishSingleFile=true", $"-p:IncludeNativeLibrariesForSelfExtract={hasLibrariesInside}",
            "-o", directory, "-v", "quiet", "-nologo"
        };
        CommandResult result = CommandLine.Run("dotnet", arguments.Concat(options).ToArray());

        if (result.ExitCode != 0)
            throw new ReleaseException($"'{project}' couldn't be built.\n{result.Output}");

        PackedFile[] files = Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(directory, path))
            .Order(StringComparer.Ordinal)
            .Select(name => new PackedFile(name, File.ReadAllBytes(Path.Combine(directory, name)), IsProgram(name)))
            .ToArray();

        return !hasLibrariesInside || files.Length == 1
            ? files
            : throw new ReleaseException(
                $"These files didn't go into the program: {string.Join(", ", files.Where(file => !file.IsProgram).Select(file => file.Path))}");
    }

    private static string GetRuntime(ReleasePlatform platform) => platform switch
    {
        ReleasePlatform.Windows => "win-x64",
        ReleasePlatform.Mac => "osx-arm64",
        _ => "linux-x64"
    };

    private static string FindSourceDirectory()
    {
        for (DirectoryInfo directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Player", "Player.csproj")))
                return directory.FullName;
        }

        return null;
    }
}
