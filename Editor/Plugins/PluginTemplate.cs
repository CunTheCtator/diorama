using System.Linq;

namespace Diorama.Editor;

public static class PluginTemplate
{
    private const string Command = """
        using Diorama;

        public sealed class NAME : Plugin
        {
            [Command("COMMAND")]
            public void Run(string message)
            {
                ShowNotice(message);
            }
        }

        """;
    private const string Screen = """
        using Diorama;

        public sealed class NAME : Plugin
        {
            [Command("COMMAND")]
            public void Open() => ShowScreen(new NAMEScreen());
        }

        public sealed class NAMEScreen : PluginScreen
        {
            public override bool IsOverlay => true;

            public override void Open()
            {
                AddShade();
                AddText("NAME", 960, 320, size: 72f, isCentered: true);
                AddButton("Close", 780, 520, Finish, width: 360);
            }
        }

        """;
    private const string AlwaysOnScreen = """
        using Diorama;
        using Microsoft.Xna.Framework;

        public sealed class NAME : Plugin
        {
            [Saved("amount")] private int _amount;

            [Command("COMMAND")]
            public void Change(int amount) => _amount += amount;

            [Draw(Layer.AboveText)]
            public void Show(Canvas canvas)
            {
                canvas.DrawRectangle(40, 40, 400, 90, Color.Black, 0.6f);
                canvas.DrawText($"NAME: {_amount}", 64, 62);
            }
        }

        """;

    public static string GetClassName(string name) => char.ToUpperInvariant(name[0]) + name[1..];

    public static string GetCommandName(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    public static string GetExample(string name, PluginKind kind)
    {
        string argument = kind switch
        {
            PluginKind.Command => " \"It works\"",
            PluginKind.AlwaysOnScreen => " 5",
            _ => ""
        };

        return $"@{GetCommandName(name)}{argument}";
    }

    public static string Create(string name, PluginKind kind)
    {
        string template = kind switch
        {
            PluginKind.Screen => Screen,
            PluginKind.AlwaysOnScreen => AlwaysOnScreen,
            _ => Command
        };

        return template.ReplaceLineEndings("\n").Replace("COMMAND", GetCommandName(name)).Replace("NAME", GetClassName(name));
    }

    public static string FindProblem(string name, PluginCatalog plugins)
    {
        string command = GetCommandName(name);
        string className = GetClassName(name);
        var commands = new CommandRegistry();
        BuiltInCommands.Register(commands, null, null);

        if (!char.IsLetter(name[0]))
            return "The name has to start with a letter";

        if (CommandRegistry.IsReserved(command) || commands.TryGet(command, out _) || plugins.Commands.ContainsKey(command))
            return $"There is already a command '@{command}'";

        return typeof(Plugin).Assembly.GetExportedTypes().Any(type => type.Name == className || type.Name == className + "Screen")
            ? $"The engine already uses the name '{className}'"
            : null;
    }
}
