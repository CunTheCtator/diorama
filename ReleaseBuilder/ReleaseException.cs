using System;

namespace Diorama.ReleaseBuilder;

public class ReleaseException : Exception
{
    public ReleaseException(string message)
        : base(message)
    {
    }
}
