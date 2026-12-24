namespace Diorama;

public sealed class SaveException : GameFileException
{
    public SaveException(string message)
        : base(message)
    {
    }
}
