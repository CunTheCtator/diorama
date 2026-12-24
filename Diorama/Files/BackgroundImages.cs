namespace Diorama;

public static class BackgroundImages
{
    public static string Find(GameFiles files, AliasTable aliases, string name)
    {
        string path = $"images/backgrounds/{name}.png";
        string illustrationPath = $"images/cgs/{name}.png";

        return aliases.Resolve(name, !files.Exists(path) && files.Exists(illustrationPath) ? illustrationPath : path);
    }
}
