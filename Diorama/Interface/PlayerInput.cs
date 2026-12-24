using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed record PlayerInput(
    Point MousePosition,
    bool IsClicked = false,
    int ScrollDirection = 0,
    IReadOnlyCollection<Keys> PressedKeys = null,
    IReadOnlyCollection<Keys> HeldKeys = null,
    bool IsMouseDown = false
)
{
    public bool IsPressed(Keys key) => PressedKeys is not null && PressedKeys.Contains(key);

    public bool IsHeld(Keys key) => HeldKeys is not null && HeldKeys.Contains(key);
}
