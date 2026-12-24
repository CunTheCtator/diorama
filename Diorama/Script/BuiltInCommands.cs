namespace Diorama;

public static class BuiltInCommands
{
    public static void Register(CommandRegistry commands, DioramaEngine engine, INovelContent novel)
    {
        new StageCommands(engine, novel).Register(commands);
        new AudioCommands(engine, novel).Register(commands);
        new TextCommands(engine).Register(commands);
    }
}
