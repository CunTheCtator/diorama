using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public sealed class PreparedNovel : IDisposable
{
    public Novel Novel { get; }
    public string BuildDirectory { get; }
    public string PluginPath { get; }

    private PreparedNovel(Novel novel, byte[] plugins)
    {
        Novel = novel;
        BuildDirectory = Directory.CreateTempSubdirectory("Diorama").FullName;

        if (plugins is null)
            return;

        PluginPath = Path.Combine(BuildDirectory, PluginCompiler.AssemblyName + ".dll");
        File.WriteAllBytes(PluginPath, plugins);
    }

    public static PreparedNovel Prepare(Novel novel)
    {
        PluginBuild plugins = novel.CompilePlugins();

        return plugins.Problems.Count == 0
            ? new PreparedNovel(novel, plugins.Assembly)
            : throw new NovelProblemException(plugins.Problems);
    }

    public static bool TryPlay()
    {
        if (!LaunchOptions.Has(LaunchOptions.Play))
            return false;

        if (LaunchOptions.Has(LaunchOptions.Preview))
        {
            PreviewServer.Run();
            return true;
        }

        using var game = new DioramaEngine();
        game.Run();
        return true;
    }

    public CommandResult Play() => Run();

    public CommandResult Play(string label, IReadOnlyDictionary<string, object> values)
    {
        return Run(LaunchOptions.Label, label, LaunchOptions.Values, StartingValues.Write(values));
    }

    public ReleaseNotes Check()
    {
        CommandResult result = Run(LaunchOptions.Check);
        string[] lines = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (result.ExitCode != 0)
            throw new NovelProblemException(lines);

        return new ReleaseNotes(FindNotes(lines, ReleaseChecker.UnusedImagePrefix), FindNotes(lines, ReleaseChecker.UnusedLabelPrefix));
    }

    private static IReadOnlyList<string> FindNotes(IEnumerable<string> lines, string prefix)
    {
        return lines.Where(line => line.StartsWith(prefix)).Select(line => line[prefix.Length..]).ToArray();
    }

    public void Dispose() => Directory.Delete(BuildDirectory, recursive: true);

    private CommandResult Run(params string[] options)
    {
        IEnumerable<string> arguments = options.Prepend(LaunchOptions.Play).Concat(new[] { LaunchOptions.Game, Novel.GameDirectory });

        if (PluginPath is not null)
            arguments = arguments.Concat(new[] { LaunchOptions.Plugins, PluginPath });

        return CommandLine.Run(CommandLine.StartSelf(arguments));
    }
}
