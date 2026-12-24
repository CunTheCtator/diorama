using System;
using System.Collections.Generic;

namespace Diorama;

public sealed class PreviewSampleScene
{
    private static readonly string[] Choices = { "This is how a choice looks", "This is another one", "And a third" };

    private readonly DioramaEngine _engine;
    private readonly Story _story;

    private string _problem;

    public PreviewSampleScene(DioramaEngine engine, Story story)
    {
        _engine = engine;
        _story = story;
    }

    public string Show(PreviewSample sample, string background)
    {
        _story.Stop();
        Try(() => _story.ChangeScene(new Scene(background == "" ? null : new Sprite(_engine.Textures.Get(background))), 0f));

        CharacterProfile character = _engine.Characters.GetValueOrDefault(sample.Character ?? "");

        if (character is not null)
            Try(() => ShowCharacter(character, sample));

        if (sample.Kind == PreviewSampleKind.NovelPage)
        {
            _story.SetNovelMode(true);
            _story.ShowStill(new SavedLine(null, "On a novel page, the lines stay on the screen one below the other until the page is full.", false));
        }

        _story.ShowStill(character is null
            ? new SavedLine(null, "This is how a line looks.", false)
            : new SavedLine(character.Id, $"This is how {character.DisplayName}'s lines look.", false));

        if (sample.Kind is PreviewSampleKind.Choices or PreviewSampleKind.HoveredChoice)
            _story.ShowChoices(Choices);

        if (sample.Kind == PreviewSampleKind.HoveredChoice)
            _story.HoverChoice(0);

        if (sample.Kind == PreviewSampleKind.ActiveButton)
            _story.ShowActiveButton();

        _story.Settle();
        return _problem;
    }

    private void ShowCharacter(CharacterProfile character, PreviewSample sample)
    {
        if (sample.Expression is null)
            return;

        if (sample.Outfit is not null)
            _engine.Outfits.Set(character.Id, sample.Outfit);

        if (sample.Item is not null)
            _engine.HeldItems.Set(character.Id, sample.Item);

        Expression expression = _engine.LoadExpression(character, sample.Expression);
        _story.CurrentScene.Add(new CharacterSprite(character.Id, StagePosition.Center, character.Scale, expression));
    }

    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (GameFileException exception)
        {
            _problem ??= exception.Message;
        }
    }
}
