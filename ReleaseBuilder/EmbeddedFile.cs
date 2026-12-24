using System.IO;
using System.Reflection;

namespace Diorama.ReleaseBuilder;

public static class EmbeddedFile
{
    public static byte[] Read(string name) => TryRead(typeof(EmbeddedFile).Assembly, name);

    public static byte[] TryRead(Assembly assembly, string name)
    {
        using Stream stream = assembly?.GetManifestResourceStream(name);

        if (stream is null)
            return null;

        var content = new byte[stream.Length];
        stream.ReadExactly(content);
        return content;
    }
}
