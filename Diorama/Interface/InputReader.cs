using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class InputReader
{
    private KeyboardState _previousKeyboard;
    private MouseState _previousMouse;

    public PlayerInput Read(VirtualScreen screen, bool isWindowActive)
    {
        KeyboardState keyboard = Keyboard.GetState();
        MouseState mouse = Mouse.GetState();
        Sdl.GetMouseState(out int mouseX, out int mouseY);
        var input = new PlayerInput(screen.ToStage(new Point(mouseX, mouseY)));

        if (isWindowActive)
        {
            input = input with
            {
                IsClicked = mouse.LeftButton == ButtonState.Pressed &&
                            _previousMouse.LeftButton == ButtonState.Released,
                ScrollDirection = Math.Sign(mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue),
                IsMouseDown = mouse.LeftButton == ButtonState.Pressed,
                HeldKeys = keyboard.GetPressedKeys(),
                PressedKeys = keyboard.GetPressedKeys().Where(_previousKeyboard.IsKeyUp).ToArray()
            };
        }

        _previousKeyboard = keyboard;
        _previousMouse = mouse;
        return input;
    }
}
