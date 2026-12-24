namespace Diorama;

public sealed class AudioCommands
{
    private readonly DioramaEngine _engine;
    private readonly INovelContent _novel;

    public AudioCommands(DioramaEngine engine, INovelContent novel)
    {
        _engine = engine;
        _novel = novel;
    }

    public void Register(CommandRegistry commands)
    {
        commands.Register("play", Play, command => _novel.CheckSound(GetPath(command)));
        commands.Register("stop", Stop, CheckStop);
    }

    private void Play(CommandStatement command)
    {
        string path = GetPath(command);

        if (command.Arguments[0] == "music")
            _engine.Audio.PlayMusic(path, _engine.Config.MusicFadeSeconds);
        else if (!_engine.IsSkipping)
            _engine.Audio.PlayEffect(path);
    }

    private string GetPath(CommandStatement command)
    {
        if (command.Arguments.Count != 2 || command.Keywords.Count > 0 || command.Arguments[0] is not ("music" or "sfx"))
            throw new CommandException("'@play' should look like '@play music summer' or '@play sfx door'.");

        string kind = command.Arguments[0];
        string name = command.Arguments[1];
        return SoundPaths.Find(_novel.Files, _novel.Aliases, kind, name);
    }

    private void Stop(CommandStatement command)
    {
        CheckStop(command);
        _engine.Audio.StopMusic(_engine.Config.MusicStopSeconds);
    }

    private static void CheckStop(CommandStatement command)
    {
        if (command.Arguments.Count != 1 || command.Keywords.Count > 0 || command.Arguments[0] != "music")
            throw new CommandException("'@stop' should look like '@stop music'.");
    }
}
