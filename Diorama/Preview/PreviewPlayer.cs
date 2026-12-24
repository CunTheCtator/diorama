using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class PreviewPlayer
{
    private static readonly HashSet<string> SceneCommands = new() { "scene", "show", "hide", "move", "camera" };

    private readonly DioramaEngine _engine;
    private readonly Story _story;

    private bool _isNovelMode;

    public string Music { get; private set; }
    public string Problem { get; private set; }

    public PreviewPlayer(DioramaEngine engine, Story story)
    {
        _engine = engine;
        _story = story;
    }

    public void Show(PreviewPath path)
    {
        IReadOnlyList<PreviewStep> steps = path.Steps;
        int lastScene = steps.ToList().FindLastIndex(step => step.IsCommand("scene"));
        int lastText = steps.ToList().FindLastIndex(step => step.IsText);
        Label label = null;

        _story.Stop();
        StartingValues.Fill(_story.Script, _engine.Variables);

        for (int index = 0; index < steps.Count; index++)
        {
            PreviewStep step = steps[index];

            if (step.Label != label)
                _engine.Aliases.ClearLocal();

            label = step.Label;

            if (step.IsText && index != lastText && !_isNovelMode)
                continue;

            string problem = FindProblem(() => Apply(step.Statement, index >= lastScene));

            if (index >= lastScene && step.Statement is not AssignmentStatement && problem is not null)
                Problem ??= $"{label.FileName}, line {step.Statement.Line}: {problem}";
        }

        if (steps.Count > 0 && steps[^1].Statement is MenuStatement menu)
            _story.ShowChoices(GetChoices(menu));
        else if (steps.Count > 0 && !steps[^1].IsText)
            _story.ShowStill(null);

        _story.Settle();
    }

    private void Apply(Statement statement, bool isInLastScene)
    {
        switch (statement)
        {
            case DialogueStatement dialogue:
                ShowDialogue(dialogue);
                break;
            case NarrationStatement narration:
                _story.ShowStill(SavedLine.From(narration with { Text = Format(narration.Text) }));
                break;
            case AssignmentStatement assignment:
                _engine.Variables.Set(assignment.Variable, assignment.Value.Evaluate(_engine.Variables));
                break;
            case CommandStatement command:
                Run(command, isInLastScene);
                break;
        }
    }

    private void ShowDialogue(DialogueStatement dialogue)
    {
        SavedLine line = SavedLine.From(dialogue with { Text = Format(dialogue.Text) });

        if (_engine.Characters.ContainsKey(dialogue.Speaker))
        {
            _story.ShowStill(line);
            return;
        }

        _story.ShowStill(line with { Speaker = null });
        throw new CommandException($"Unknown character '{dialogue.Speaker}'.");
    }

    private void Run(CommandStatement command, bool isInLastScene)
    {
        if (command.Name == "alias" && command.Arguments.Count == 2)
            _engine.Aliases.AddLocal(command.Arguments[0], command.Arguments[1]);
        else if (command.Name == "play" && command.Arguments.Count == 2 && command.Arguments[0] == "music")
            Music = command.Arguments[1];
        else if (command.Name == "stop")
            Music = null;
        else if (command.Name == "show" && !isInLastScene)
            RememberLayers(command);
        else if (command.Name is "nvl" or "adv")
            SetNovelMode(command);
        else if (command.Name == "clear" || isInLastScene && SceneCommands.Contains(command.Name))
            Execute(command);
    }

    private void SetNovelMode(CommandStatement command)
    {
        Execute(command);
        _isNovelMode = command.Name == "nvl";
    }

    private void Execute(CommandStatement command)
    {
        _engine.Commands.TryGet(command.Name, out CommandHandler handler);
        handler(command);
    }

    private void RememberLayers(CommandStatement command)
    {
        if (command.Arguments.Count == 0)
            return;

        if (CommandReader.GetText(command, "outfit") is string outfit)
            _engine.Outfits.Set(command.Arguments[0], outfit);

        if (CommandReader.GetText(command, "holding") is not string item)
            return;

        if (item == CharacterImages.NoItem)
            _engine.HeldItems.Remove(command.Arguments[0]);
        else
            _engine.HeldItems.Set(command.Arguments[0], item);
    }

    private IReadOnlyList<string> GetChoices(MenuStatement menu)
    {
        MenuChoice[] available = menu.Choices.Where(IsAvailable).ToArray();
        return (available.Length > 0 ? available : menu.Choices).Select(choice => Format(choice.Text)).ToArray();
    }

    private bool IsAvailable(MenuChoice choice)
    {
        try
        {
            return choice.Condition is null || choice.Condition.IsTrue(_engine.Variables);
        }
        catch (CommandException)
        {
            return true;
        }
    }

    private string Format(string text)
    {
        try
        {
            return TextFormatter.Format(text, _engine.Variables);
        }
        catch (CommandException)
        {
            return text;
        }
    }

    private static string FindProblem(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception exception) when (exception is CommandException or GameFileException)
        {
            return exception.Message;
        }
    }
}
