using System;
using Microsoft.Xna.Framework;

namespace Diorama;

public sealed class Camera
{
    public const float MaxZoom = 10f;

    private const float Middle = 0.5f;
    private const float ShakesPerSecond = 11f;

    private readonly Tween _x = new(Middle);
    private readonly Tween _y = new(Middle);
    private readonly Tween _zoom = new(1f);
    private readonly Tween _shake = new(0f);

    private float _elapsedSeconds;

    public float X => _x.Target;
    public float Y => _y.Target;
    public float Zoom => _zoom.Target;
    public bool IsMoving => _x.IsActive || _y.IsActive || _zoom.IsActive;

    public void MoveTo(float x, float y, float zoom, float seconds = 0f, Easing easing = Easing.Smooth)
    {
        _x.Start(Math.Clamp(x, 0f, 1f), seconds, easing);
        _y.Start(Math.Clamp(y, 0f, 1f), seconds, easing);
        _zoom.Start(Math.Clamp(zoom, 1f, MaxZoom), seconds, easing);
    }

    public void Reset(float seconds = 0f, Easing easing = Easing.Smooth) => MoveTo(Middle, Middle, 1f, seconds, easing);

    public void Shake(float strength, float seconds)
    {
        _shake.Start(strength, 0f);
        _shake.Start(0f, seconds);
    }

    public void Update(float deltaSeconds)
    {
        _elapsedSeconds += deltaSeconds;
        _x.Update(deltaSeconds);
        _y.Update(deltaSeconds);
        _zoom.Update(deltaSeconds);
        _shake.Update(deltaSeconds);
    }

    public Matrix GetView(Rectangle world, Point stageSize)
    {
        float shake = _shake.Value * stageSize.Y;
        float zoom = _zoom.Value * (1f + shake * 2f / stageSize.Y);
        float centerX = KeepInside(world.X + _x.Value * world.Width, world.X, world.Right, stageSize.X / _zoom.Value);
        float centerY = KeepInside(world.Y + _y.Value * world.Height, world.Y, world.Bottom, stageSize.Y / _zoom.Value);
        float phase = _elapsedSeconds * ShakesPerSecond * MathF.Tau;

        return Matrix.CreateTranslation(-centerX, -centerY, 0f)
            * Matrix.CreateScale(zoom, zoom, 1f)
            * Matrix.CreateTranslation(
                stageSize.X / 2f + MathF.Sin(phase) * shake,
                stageSize.Y / 2f + MathF.Sin(phase * 0.73f + 1f) * shake,
                0f
            );
    }

    private static float KeepInside(float center, float start, float end, float viewSize)
    {
        float margin = Math.Min(viewSize, end - start) / 2f;
        return Math.Clamp(center, start + margin, end - margin);
    }
}
