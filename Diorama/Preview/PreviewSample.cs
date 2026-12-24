namespace Diorama;

public sealed record PreviewSample(PreviewSampleKind Kind, string Caption)
{
    public string Character { get; init; }
    public string Expression { get; init; }
    public string Outfit { get; init; }
    public string Item { get; init; }
    public bool ShowsEndings { get; init; }
    public int Page { get; init; }
}
