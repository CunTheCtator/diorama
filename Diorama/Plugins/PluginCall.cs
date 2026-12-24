namespace Diorama;

internal sealed record PluginCall(Plugin Plugin, string Action, ScriptPlace Place = null, bool IsCommand = false, PluginTask Task = null)
{
    public BuiltInScreen? Replaced { get; init; }
    public bool IsFromPlayer { get; init; }
}
