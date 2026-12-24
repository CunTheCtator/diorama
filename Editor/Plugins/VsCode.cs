using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Diorama.Editor;

public static class VsCode
{
    public const string Website = "code.visualstudio.com";

    private const string MacProgram = "Visual Studio Code.app/Contents/Resources/app/bin/code";
    private const string WindowsProgram = "Microsoft VS Code";
    private const string FlatpakProgram = "flatpak/exports/bin/com.visualstudio.code";

    public static string FindProgram() => FindPlaces().FirstOrDefault(File.Exists);

    public static ProcessStartInfo CreateStart(string program, string directory, string file, int line)
    {
        var start = new ProcessStartInfo(program) { UseShellExecute = false };
        start.ArgumentList.Add(directory);
        start.ArgumentList.Add("--goto");
        start.ArgumentList.Add($"{file}:{line}");
        start.Environment.Remove("ELECTRON_RUN_AS_NODE");
        return start;
    }

    private static IEnumerable<string> FindPlaces()
    {
        string home = GetFolder(Environment.SpecialFolder.UserProfile);
        string[] searched = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

        if (OperatingSystem.IsWindows())
        {
            return new[]
                {
                    Path.Combine(GetFolder(Environment.SpecialFolder.LocalApplicationData), "Programs", WindowsProgram),
                    Path.Combine(GetFolder(Environment.SpecialFolder.ProgramFiles), WindowsProgram)
                }
                .Concat(searched.Where(directory => File.Exists(Path.Combine(directory, "code.cmd"))).Select(directory => Path.Combine(directory, "..")))
                .Select(directory => Path.GetFullPath(Path.Combine(directory, "Code.exe")));
        }

        IEnumerable<string> usual = OperatingSystem.IsMacOS()
            ? new[] { Path.Combine("/Applications", MacProgram), Path.Combine(home, "Applications", MacProgram) }
            : new[] { Path.Combine("/var/lib", FlatpakProgram), Path.Combine(home, ".local/share", FlatpakProgram) };

        return searched.Select(directory => Path.Combine(directory, "code")).Concat(usual);
    }

    private static string GetFolder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
}
