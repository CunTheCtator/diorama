using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class NovelSource : INovelContent
{
    private readonly ScriptReader _reader;
    private readonly List<GameFileException> _problems = new();
    private readonly bool _hasAliases;

    public GameFiles Files { get; }
    public AliasTable Aliases { get; } = new();
    public GameConfig Config { get; }
    public InterfaceLook Look { get; }
    public GalleryConfig GalleryConfig { get; }
    public IReadOnlyDictionary<string, CharacterProfile> Characters { get; }
    public CharacterImages CharacterImages { get; }
    public Script Script { get; }

    public bool HasAllSettings => _hasAliases && Config is not null && Look is not null && GalleryConfig is not null && Characters is not null;

    public NovelSource(GameFiles files)
    {
        Files = files;
        CharacterImages = new CharacterImages(this);
        _reader = new ScriptReader(files);
        _problems.AddRange(_reader.Problems);

        Config = Load(() => GameConfig.From(SettingsFile.Load(files, "config.cdio")));
        Characters = Load(() => CharacterProfile.AllFrom(SettingsFile.Load(files, "characters.cdio")));
        Look = Load(() => InterfaceLook.Load(files));
        GalleryConfig = Load(() => GalleryConfig.Load(files));
        _hasAliases = Load(() =>
        {
            Aliases.LoadGlobal(files);
            return Aliases;
        }) is not null;
        Script = new Script(_reader.Labels);
    }

    public IReadOnlyList<string> FindProblems(CommandRegistry commands, IEnumerable<string> outsideVariables, INovelContent content)
    {
        IEnumerable<string> variables = Config is null ? null : outsideVariables.Concat(Config.Globals.Keys).Concat(_reader.UnreadVariables);
        IEnumerable<string> endings = GalleryConfig?.Endings.Select(ending => ending.Name);

        List<string> problems = _problems
            .Concat(ScriptChecker.FindProblems(Script, commands, Characters, variables, endings, _reader.UnreadLabels))
            .Select(problem => problem.Message)
            .ToList();

        if (Config is not null && !Script.Labels.ContainsKey(Config.StartLabel) && !_reader.UnreadLabels.Contains(Config.StartLabel))
            problems.Add(Interpreter.DescribeMissingStart(Config.StartLabel));

        if (HasAllSettings)
            problems.AddRange(ReleaseChecker.FindProblems(content, commands, Script));

        return problems.Distinct().ToArray();
    }

    public IReadOnlyList<string> FindFileProblems() => _problems.Select(problem => problem.Message).ToArray();

    public IReadOnlyList<Label> FindUnusedLabels()
    {
        return Config is null ? Array.Empty<Label>() : UnusedLabelFinder.Find(Script, Config.StartLabel, _reader.UnreadJumps);
    }

    public void CheckImage(string path)
    {
        foreach (string layer in TextureLibrary.GetLayers(path))
        {
            if (!Files.Exists(layer))
                throw new GameFileException(TextureLibrary.DescribeMissing(layer));
        }
    }

    public void CheckSound(string path)
    {
        if (!Files.Exists(path))
            throw new GameFileException(SoundFile.DescribeMissing(path));
    }

    private T Load<T>(Func<T> load) where T : class
    {
        try
        {
            return load();
        }
        catch (GameFileException exception)
        {
            _problems.Add(exception);
            return null;
        }
    }
}
