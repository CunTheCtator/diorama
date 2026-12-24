using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class ChoiceMenu
{
    private float _seconds;
    private float _secondsLeft;

    public IReadOnlyList<Choice> Choices { get; }

    internal Choice TimedChoice { get; private set; }
    internal IReadOnlyList<Choice> VisibleChoices { get; private set; }
    internal bool CanBePicked => Choices.Any(choice => !choice.IsHidden && (TimedChoice is not null || !choice.IsDisabled));
    internal float TimeLeft => _secondsLeft / _seconds;

    internal ChoiceMenu(IReadOnlyList<Choice> choices)
    {
        Choices = choices;
    }

    public void PickAfter(float seconds, Choice choice)
    {
        if (!float.IsFinite(seconds) || seconds <= 0f)
            throw new InvalidOperationException("PickAfter(...) needs more than 0 seconds");

        if (!Choices.Contains(choice))
            throw new InvalidOperationException("PickAfter(...) needs a choice of this menu");

        _seconds = seconds;
        _secondsLeft = seconds;
        TimedChoice = choice;
    }

    internal void Finish() => VisibleChoices = Choices.Where(choice => !choice.IsHidden).ToArray();

    internal bool CountDown(float deltaSeconds)
    {
        if (TimedChoice is null)
            return false;

        _secondsLeft = Math.Max(_secondsLeft - deltaSeconds, 0f);
        return _secondsLeft == 0f;
    }
}
