using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record SaveSlot(string Name, SaveSummary Summary)
{
    public const string Quicksave = "quicksave";

    public static readonly IReadOnlyList<string> Autosaves = new[] { "autosave1", "autosave2", "autosave3" };

    public bool IsQuicksave => Name == Quicksave;
    public bool IsAutosave => Autosaves.Contains(Name);
    public string Title => IsQuicksave ? "Quicksave" : IsAutosave ? "Autosave" : $"Save {Name}";
    public string Description => IsQuicksave ? "the quicksave" : IsAutosave ? "this autosave" : Title;
    public DateTime SavedAt => Summary?.SavedAt ?? DateTime.MinValue;
}
