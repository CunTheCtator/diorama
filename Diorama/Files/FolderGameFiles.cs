using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Diorama;

public sealed class FolderGameFiles : GameFiles
{
    private readonly string _directory;

    public FolderGameFiles(string directory)
    {
        _directory = directory;
    }

    public override IEnumerable<string> GetFiles(string directory, string extension, bool isRecursive = false)
    {
        string path = Path.Combine(_directory, directory);

        return Directory.Exists(path)
            ? Directory.GetFiles(path, "*" + extension, isRecursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                .Select(file => Path.Combine(directory, Path.GetRelativePath(path, file)))
            : Enumerable.Empty<string>();
    }

    public override FolderWatcher Watch() => new(_directory);

    protected override bool HasFile(string name) => File.Exists(Path.Combine(_directory, name));

    protected override byte[] ReadFile(string name)
    {
        string path = Path.Combine(_directory, name);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }
}
