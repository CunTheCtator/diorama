namespace Diorama;

public sealed class TextCommands
{
    private readonly DioramaEngine _engine;

    public TextCommands(DioramaEngine engine)
    {
        _engine = engine;
    }

    public void Register(CommandRegistry commands)
    {
        commands.Register("nvl", command => Run(command, isNovel: true), CheckUsage);
        commands.Register("adv", command => Run(command, isNovel: false), CheckUsage);
        commands.Register("clear", Clear, CheckUsage);
    }

    private void Run(CommandStatement command, bool isNovel)
    {
        CheckUsage(command);
        _engine.SetNovelMode(isNovel);
    }

    private void Clear(CommandStatement command)
    {
        CheckUsage(command);
        _engine.ClearText();
    }

    private static void CheckUsage(CommandStatement command)
    {
        if (command.Arguments.Count > 0 || command.Keywords.Count > 0)
            throw new CommandException($"'@{command.Name}' must be on its own, with nothing after it.");
    }
}
