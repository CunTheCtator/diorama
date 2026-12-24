using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Field)]
public sealed class RangeAttribute : Attribute
{
    public double Min { get; }
    public double Max { get; }

    public RangeAttribute(double min, double max)
    {
        Min = min;
        Max = max;
    }
}
