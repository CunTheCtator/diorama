using System;

namespace Diorama;

public class GameFileException : Exception
{
    public GameFileException(string message)
        : base(message)
    {
    }
}
