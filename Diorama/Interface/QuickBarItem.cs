using System;

namespace Diorama;

public sealed record QuickBarItem(string Text, Action Click, Func<bool> IsActive, Func<bool> IsVisibleWhen = null)
{
    public bool IsVisible() => IsVisibleWhen is null || IsVisibleWhen();
}
