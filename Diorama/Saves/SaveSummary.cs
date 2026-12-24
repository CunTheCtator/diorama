using System;

namespace Diorama;

public sealed record SaveSummary
{
    public required DateTime SavedAt { get; init; }
    public SavedLine Line { get; init; }
}
