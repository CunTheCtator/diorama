using System.Collections.Generic;
using System.Linq;

namespace Diorama.Editor;

public static class ProblemFinder
{
    public static NovelCheck Find(NovelFolder novel)
    {
        var source = new NovelSource(novel.GetCurrentFiles());
        IReadOnlySet<string> pluginTexts = novel.FindTextsInPlugins();
        var commands = new CommandRegistry();
        BuiltInCommands.Register(commands, null, source);
        PluginCatalog plugins = novel.ReadPlugins(commands, source);
        RegisterUnknown(commands, source, pluginTexts);

        return new NovelCheck(
            source.FindProblems(commands, pluginTexts, source)
                .Concat(plugins.Problems.Where(problem => problem is not PluginUseException || novel.Plugins.IsCurrent).Select(problem => Describe(novel, problem)))
                .Concat(novel.Plugins.Problems)
                .Select(Problem.Parse)
                .ToArray(),
            source.FindUnusedLabels().Select(label => label.Name).ToHashSet(),
            StartingValues.Find(source.Script, source.Config?.Globals ?? new Dictionary<string, object>()),
            plugins
        );
    }

    private static string Describe(NovelFolder novel, GameFileException problem)
    {
        return problem is PluginUseException use ? novel.Plugins.Describe(use) : problem.Message;
    }

    private static void RegisterUnknown(CommandRegistry commands, NovelSource source, IReadOnlySet<string> pluginTexts)
    {
        foreach (string name in FindCommandNames(source.Script.Labels.Values.SelectMany(label => label.Statements)))
        {
            if (pluginTexts.Contains(name) && !commands.TryGet(name, out _) && !CommandRegistry.IsReserved(name))
                commands.RegisterUnknown(name);
        }

        foreach (string name in FindFunctionNames(source.Script.Labels.Values.SelectMany(label => label.Statements)).Where(pluginTexts.Contains))
            commands.Functions.RegisterUnknown(name);

        foreach (string name in pluginTexts)
        {
            commands.ChoiceOptions.RegisterUnknown(name);
            commands.MenuOptions.RegisterUnknown(name);
            commands.TextTags.RegisterUnknown(name);
        }
    }

    private static IEnumerable<string> FindFunctionNames(IEnumerable<Statement> statements)
    {
        return statements.SelectMany(statement => statement.GetExpressions()
            .SelectMany(expression => expression.PluginFunctions)
            .Select(function => function.Name)
            .Concat(statement.GetBlocks().SelectMany(FindFunctionNames)));
    }

    private static IEnumerable<string> FindCommandNames(IEnumerable<Statement> statements)
    {
        foreach (Statement statement in statements)
        {
            if (statement is CommandStatement command)
                yield return command.Name;

            foreach (string name in statement.GetBlocks().SelectMany(FindCommandNames))
                yield return name;
        }
    }
}
