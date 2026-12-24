namespace Diorama;

public sealed class Choice
{
    private string _text;

    public string Text
    {
        get => _text;
        set => _text = value ?? "";
    }

    public string Note { get; set; }
    public bool WasPicked { get; }
    public bool IsDisabled { get; private set; }
    public bool IsHidden { get; private set; }
    public string Reason { get; private set; }

    internal MenuChoice Source { get; }

    internal Choice(MenuChoice source, string text, bool wasPicked)
    {
        Source = source;
        Text = text;
        WasPicked = wasPicked;
    }

    public void Disable(string reason = null)
    {
        IsDisabled = true;
        Reason ??= reason;
    }

    public void Hide() => IsHidden = true;

    internal void Expand(TextTagRegistry tags)
    {
        Text = tags.Expand(Text);
        Note = tags.Expand(Note);
        Reason = tags.Expand(Reason);
    }
}
