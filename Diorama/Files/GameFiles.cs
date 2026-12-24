using System;
using System.Collections.Generic;
using System.IO;

namespace Diorama;

public abstract class GameFiles : IDisposable
{
    private static readonly string[] LineEndings = { "\r\n", "\n", "\r" };

    public static GameFiles Open()
    {
        return PackedGameFiles.TryOpen(Environment.ProcessPath)
            ?? (GameFiles)PackedGameFiles.TryOpen(Path.Combine(AppContext.BaseDirectory, "..", "Resources", PackedGameFiles.MacFileName))
            ?? new FolderGameFiles(LaunchOptions.GetValue(LaunchOptions.Game) ?? Path.Combine(AppContext.BaseDirectory, "game"));
    }

    public bool Exists(string path) => Normalize(path) is string name && HasFile(name);

    public byte[] Read(string path) => Normalize(path) is string name ? ReadFile(name) : null;

    public string ReadText(string path)
    {
        if (Read(path) is not byte[] content)
            return null;

        using var reader = new StreamReader(new MemoryStream(content));
        return reader.ReadToEnd();
    }

    public string[] ReadLines(string path) => ReadText(path)?.Split(LineEndings, StringSplitOptions.None);

    public abstract IEnumerable<string> GetFiles(string directory, string extension, bool isRecursive = false);

    public virtual FolderWatcher Watch() => null;

    public virtual void Dispose()
    {
    }

    protected abstract bool HasFile(string name);

    protected abstract byte[] ReadFile(string name);

    public static string Normalize(string path)
    {
        var parts = new List<string>();

        foreach (string part in path.Normalize().Split('/', '\\'))
        {
            if (part is "" or ".")
                continue;

            if (part != "..")
                parts.Add(part);
            else if (parts.Count > 0)
                parts.RemoveAt(parts.Count - 1);
            else
                return null;
        }

        return string.Join('/', parts);
    }
}
