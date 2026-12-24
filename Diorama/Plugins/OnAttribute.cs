using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class OnAttribute : Attribute
{
    public GameEvent Event { get; }
    public string Only { get; init; }

    public OnAttribute(GameEvent gameEvent)
    {
        Event = gameEvent;
    }
}
