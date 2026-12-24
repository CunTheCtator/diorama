using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class CommandRegistry
{
    private static readonly HashSet<string> ReservedNames = new()
    {
        "label", "jump", "end", "if", "else", "menu", "alias"
    };

    private readonly Dictionary<string, CommandHandler> _handlers = new();
    private readonly Dictionary<string, CommandHandler> _checks = new();
    private readonly Dictionary<string, CommandHandler> _usageChecks = new();
    private readonly Dictionary<string, Func<CommandStatement, IEnumerable<string>>> _variableFinders = new();

    public FunctionRegistry Functions { get; } = new();
    public OptionRegistry ChoiceOptions { get; } = new();
    public OptionRegistry MenuOptions { get; } = new();
    public TextTagRegistry TextTags { get; } = new();

    internal Func<string, CommandHandler, CommandHandler> Guard { get; set; }
    internal IEnumerable<string> Names => _handlers.Keys;

    public static bool IsReserved(string name) => ReservedNames.Contains(name);

    public void Register(string name, CommandHandler handler, CommandHandler check = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(handler);

        if (IsReserved(name))
            throw new ArgumentException($"'@{name}' is part of the script language and can't be registered.", nameof(name));

        if (!_handlers.TryAdd(name, Guard?.Invoke(name, handler) ?? handler))
            throw new ArgumentException($"'@{name}' is already registered.", nameof(name));

        if (check is not null)
            _checks.Add(name, Guard?.Invoke(name, check) ?? check);
    }

    public void RegisterUnknown(string name)
    {
        Register(name, _ => { });
        _variableFinders.Add(name, command => command.Arguments);
    }

    internal bool TryRegister(PluginCommand command, VariableStore variables)
    {
        if (IsReserved(command.Name) || _handlers.ContainsKey(command.Name))
            return false;

        Register(command.Name, statement => command.Run(statement, variables), statement => command.Check(statement, checksFiles: true));
        _usageChecks.Add(command.Name, statement => command.Check(statement, checksFiles: false));
        _variableFinders.Add(command.Name, command.FindVariables);
        return true;
    }

    internal void Keep(IReadOnlyCollection<string> names)
    {
        foreach (string name in _handlers.Keys.Where(name => !names.Contains(name)).ToArray())
        {
            _handlers.Remove(name);
            _checks.Remove(name);
            _usageChecks.Remove(name);
            _variableFinders.Remove(name);
        }
    }

    internal IEnumerable<string> FindVariables(CommandStatement command)
    {
        return _variableFinders.TryGetValue(command.Name, out var find) ? find(command) : Enumerable.Empty<string>();
    }

    internal string FindUsageProblem(CommandStatement command)
    {
        try
        {
            if (_usageChecks.TryGetValue(command.Name, out CommandHandler check))
                check(command);

            return null;
        }
        catch (CommandException exception)
        {
            return exception.Message;
        }
    }

    public bool TryGet(string name, out CommandHandler handler) => _handlers.TryGetValue(name, out handler);

    public void Check(CommandStatement command)
    {
        if (_checks.TryGetValue(command.Name, out CommandHandler check))
            check(command);
    }
}
