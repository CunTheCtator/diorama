using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Diorama;

public static class StartingValues
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new ScriptValueConverter() } };

    public static IReadOnlyList<StartingValue> Find(Script script, IReadOnlyDictionary<string, object> globals)
    {
        var variables = new VariableStore();

        foreach ((string name, object value) in globals)
            variables.DeclareGlobal(name, value);

        Fill(script, variables);
        return variables.All.Select(variable => new StartingValue(variable.Key, variable.Value, false))
            .Concat(globals.Select(variable => new StartingValue(variable.Key, variable.Value, true)))
            .ToArray();
    }

    public static string Write(IReadOnlyDictionary<string, object> values) => JsonSerializer.Serialize(values, Options);

    public static IReadOnlyDictionary<string, object> Read(string text)
    {
        return text is null ? new Dictionary<string, object>() : JsonSerializer.Deserialize<Dictionary<string, object>>(text, Options);
    }

    public static void Fill(Script script, VariableStore variables)
    {
        List<AssignmentStatement> waiting = script.Labels.Values
            .SelectMany(label => FindAssignments(label.Statements))
            .ToList();

        while (waiting.RemoveAll(assignment => TrySet(assignment, variables)) > 0)
        {
        }
    }

    private static bool TrySet(AssignmentStatement assignment, VariableStore variables)
    {
        if (variables.All.ContainsKey(assignment.Variable) || variables.Globals.ContainsKey(assignment.Variable))
            return true;

        try
        {
            variables.Set(assignment.Variable, assignment.Value.Evaluate(variables));
            return true;
        }
        catch (Exception exception) when (exception is CommandException or GameFileException)
        {
            return false;
        }
    }

    private static IEnumerable<AssignmentStatement> FindAssignments(IEnumerable<Statement> statements)
    {
        foreach (Statement statement in statements)
        {
            if (statement is AssignmentStatement assignment)
                yield return assignment;

            foreach (AssignmentStatement inner in statement.GetBlocks().SelectMany(FindAssignments))
                yield return inner;
        }
    }
}
