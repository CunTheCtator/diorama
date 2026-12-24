namespace Diorama;

public sealed record PreviewReply(int Id, int Line, string Music, string Problem, int Width, int Height)
{
    public const int BytesPerPixel = 4;

    public bool IsSample => Line == 0;
    public int Length => Width * Height * BytesPerPixel;
}
