using System.Reflection;

namespace Diorama;

public sealed class PluginUseException : GameFileException
{
    public MemberInfo Member { get; }

    public PluginUseException(MemberInfo member, string message) : base(message)
    {
        Member = member;
    }
}
