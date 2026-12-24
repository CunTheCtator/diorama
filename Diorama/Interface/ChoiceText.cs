namespace Diorama;

public sealed record ChoiceText(StyledText Text, StyledText Detail = null, bool IsDisabled = false)
{
    private const string Separator = "  ·  ";

    public static ChoiceText From(Choice choice, TextTagRegistry tags)
    {
        string detail = choice.IsDisabled && choice.Reason is string reason
            ? choice.Note is string note ? note + Separator + reason : reason
            : choice.Note;

        return new ChoiceText(
            StyledText.Parse(choice.Text, tags),
            string.IsNullOrWhiteSpace(detail) ? null : StyledText.Parse(detail, tags),
            choice.IsDisabled
        );
    }
}
