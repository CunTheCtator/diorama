using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class ReleaseChecker
{
    public const string UnusedImagePrefix = "Unused image: ";
    public const string UnusedLabelPrefix = "Unused label: ";

    private readonly INovelContent _novel;
    private readonly CommandRegistry _commands;
    private readonly HashSet<string> _charactersWithOutfit = new();
    private readonly Dictionary<string, ScriptPlace> _shownCharacters = new();
    private readonly List<string> _problems = new();

    private ReleaseChecker(INovelContent novel, CommandRegistry commands)
    {
        _novel = novel;
        _commands = commands;
    }

    public static IReadOnlyList<string> FindProblems(INovelContent novel, CommandRegistry commands, Script script)
    {
        var checker = new ReleaseChecker(novel, commands);
        checker.CheckIcons();
        checker.CheckFonts();
        checker.CheckTitleScreen();
        checker.CheckLook();
        checker.CheckGallery();

        foreach (Label label in script.Labels.Values)
        {
            novel.Aliases.ClearLocal();
            checker.CheckStatements(label, label.Statements);
        }

        checker.CheckDefaultExpressions(script);
        checker.CheckDefaultOutfits();
        return checker._problems.Distinct().ToArray();
    }

    private void CheckIcons()
    {
        foreach (string path in new[] { _novel.Config.GetLogoPath(_novel.Aliases), _novel.Config.GetIconPath(_novel.Aliases) })
        {
            if (path is not null)
                Try("", () => _novel.CheckImage(path));
        }
    }

    private void CheckFonts()
    {
        foreach (string font in new[] { _novel.Config.Font, _novel.Config.BoldFont })
        {
            if (font is not null && !_novel.Files.Exists(font))
                _problems.Add(FontLoader.DescribeMissing(font));
        }
    }

    private void CheckTitleScreen()
    {
        TitleScreenConfig title = _novel.Config.TitleScreen;

        if (title.Background is string background)
            Try("", () => _novel.CheckImage(BackgroundImages.Find(_novel.Files, _novel.Aliases, background)));

        if (title.Music is string music)
            Try("", () => _novel.CheckSound(SoundPaths.Find(_novel.Files, _novel.Aliases, SoundPaths.Music, music)));
    }

    private void CheckLook()
    {
        foreach (string image in _novel.Look.Images)
            Try("", () => _novel.CheckImage(InterfaceLook.GetImagePath(_novel.Aliases, image)));
    }

    private void CheckGallery()
    {
        GalleryConfig config = _novel.GalleryConfig;

        if (!config.IsEnabled)
            return;

        foreach (string name in config.Images.Select(image => image.Name).Concat(config.Hidden))
            Try($"{GalleryConfig.FileName}: ", () => _novel.CheckImage(Gallery.FindFile(_novel.Files, _novel.Aliases, name)));
    }

    private void CheckStatements(Label label, IReadOnlyList<Statement> statements)
    {
        foreach (Statement statement in statements)
        {
            if (statement is NarrationStatement narration)
                CheckText(label, narration.Text, narration.Line);
            else if (statement is DialogueStatement dialogue)
                CheckText(label, dialogue.Text, dialogue.Line);

            if (statement is CommandStatement command)
                CheckCommand(label, command);
            else if (statement is DialogueStatement { Voice: string voice })
                Try($"{label.FileName}, line {statement.Line}: ", () => _novel.CheckSound(SoundPaths.Find(_novel.Files, _novel.Aliases, SoundPaths.Voice, voice)));
            else if (statement is MenuStatement menu)
                CheckMenu(label, menu);

            foreach (IReadOnlyList<Statement> block in statement.GetBlocks())
                CheckStatements(label, block);
        }
    }

    private void CheckMenu(Label label, MenuStatement menu)
    {
        CheckOptions(label, menu.Line, _commands.MenuOptions, menu.Options);

        foreach (MenuChoice choice in menu.Choices)
        {
            CheckText(label, choice.Text, choice.Line);
            CheckOptions(label, choice.Line, _commands.ChoiceOptions, choice.Options);
        }
    }

    private void CheckText(Label label, string text, int line)
    {
        if (TextTagParser.FindProblem(text, _commands.TextTags, checksFiles: true) is string problem)
            _problems.Add($"{label.FileName}, line {line}: {problem}");
    }

    private void CheckOptions(Label label, int line, OptionRegistry registry, IReadOnlyDictionary<string, IReadOnlyList<string>> options)
    {
        foreach ((string name, IReadOnlyList<string> values) in options)
            Try($"{label.FileName}, line {line}: ", () => registry.Check(name, values, checksFiles: true));
    }

    private void CheckCommand(Label label, CommandStatement command)
    {
        if (command.Name != "alias")
            Try($"{label.FileName}, line {command.Line}: ", () => _commands.Check(command));
        else if (command.Arguments.Count == 2)
            _novel.Aliases.AddLocal(command.Arguments[0], command.Arguments[1]);

        if (command.Name != "show" || command.Arguments.Count == 0)
            return;

        _shownCharacters.TryAdd(command.Arguments[0], new ScriptPlace(label.FileName, command.Line));

        if (command.Keywords.ContainsKey("outfit"))
            _charactersWithOutfit.Add(command.Arguments[0]);
    }

    private void CheckDefaultExpressions(Script script)
    {
        _novel.Aliases.ClearLocal();

        foreach ((string name, ScriptPlace place) in DefaultExpressionFinder.Find(script, _novel.Config.StartLabel))
        {
            if (_novel.Characters.TryGetValue(name, out CharacterProfile profile))
                Try($"{place.FileName}, line {place.Line}: ", () => _novel.CharacterImages.CheckExpression(profile, CharacterImages.DefaultExpression));
        }
    }

    private void CheckDefaultOutfits()
    {
        foreach ((string name, ScriptPlace place) in _shownCharacters)
        {
            if (!_charactersWithOutfit.Contains(name) && _novel.Characters.TryGetValue(name, out CharacterProfile profile))
                Try($"{place.FileName}, line {place.Line}: ", () => _novel.CharacterImages.CheckDefaultOutfit(profile));
        }
    }

    private void Try(string place, Action check)
    {
        try
        {
            check();
        }
        catch (Exception exception) when (exception is CommandException or GameFileException)
        {
            _problems.Add(place + exception.Message);
        }
    }
}
