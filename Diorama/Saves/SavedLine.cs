namespace Diorama;

public sealed record SavedLine(string Speaker, string Text, bool IsThought)
{
    public string Voice { get; init; }

    public static SavedLine From(Statement statement) => statement switch
    {
        DialogueStatement dialogue => new SavedLine(dialogue.Speaker, dialogue.Text, dialogue.IsThought) { Voice = dialogue.Voice },
        NarrationStatement narration => new SavedLine(null, narration.Text, false),
        _ => null
    };

    public StyledText GetStyledText(TextTagRegistry tags = null)
    {
        StyledText text = StyledText.Parse(Text, tags);
        return IsThought ? text.ToItalic() : text;
    }
}
