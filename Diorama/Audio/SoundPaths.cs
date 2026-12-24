using System.Linq;

namespace Diorama;

public static class SoundPaths
{
    public const string Music = "music";
    public const string Voice = "voice";

    public static string Find(GameFiles files, AliasTable aliases, string kind, string name)
    {
        string path = $"audio/{kind}/{name}";
        return aliases.Resolve(name, SoundFile.Extensions.Select(extension => path + extension).FirstOrDefault(files.Exists) ?? path);
    }
}
