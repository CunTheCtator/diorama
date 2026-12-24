using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Field)]
public sealed class OneOfAttribute : Attribute
{
    public string[] Values { get; }

    public OneOfAttribute(params string[] values)
    {
        Values = values;
    }
}
