using System;
using Microsoft.Xna.Framework;

namespace Diorama;

public sealed class Tween
{
    private float _from;
    private float _to;
    private float _elapsed;
    private float _duration;
    private Easing _easing;

    public float Value { get; private set; }
    public float Target => _to;
    public bool IsActive => _elapsed < _duration;

    public Tween(float initialValue)
    {
        Value = _from = _to = initialValue;
    }

    public void Start(float target, float seconds, Easing easing = Easing.Linear)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);

        _from = Value;
        _to = target;
        _elapsed = 0f;
        _duration = seconds;
        _easing = easing;

        if (!IsActive)
            Value = target;
    }

    public void Update(float deltaSeconds)
    {
        if (!IsActive)
            return;

        _elapsed = Math.Min(_elapsed + deltaSeconds, _duration);
        Value = IsActive
            ? MathHelper.Lerp(_from, _to, Ease(_elapsed / _duration))
            : _to;
    }

    private float Ease(float progress) => _easing switch
    {
        Easing.In => progress * progress * progress,
        Easing.Out => 1f - MathF.Pow(1f - progress, 3f),
        Easing.Smooth => progress * progress * (3f - 2f * progress),
        _ => progress
    };
}
