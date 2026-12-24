using System;

namespace Diorama;

public sealed class CommandException : Exception
{
    public CommandException(string message)
        : base(message)
    {
    }
}
