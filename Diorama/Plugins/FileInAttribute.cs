using System;

namespace Diorama;

[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Field)]
public sealed class FileInAttribute : Attribute
{
    public string Directory { get; }

    public FileInAttribute(string directory)
    {
        Directory = directory;
    }
}
