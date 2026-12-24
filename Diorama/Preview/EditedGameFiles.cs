using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Diorama;

public sealed class EditedGameFiles : GameFiles
{
    private static readonly string[] TextExtensions = { ".dio", ".cdio" };

    private readonly GameFiles _files;

    public IReadOnlyDictionary<string, string> Texts { get; set; } = new Dictionary<string, string>();

    public EditedGameFiles(GameFiles files)
    {
        _files = files;
    }

    public static bool IsText(string name) => !name.Contains('/') && TextExtensions.Any(extension => name.EndsWith(extension));

    public override IEnumerable<string> GetFiles(string directory, string extension, bool isRecursive = false)
    {
        return directory == "" && TextExtensions.Contains(extension)
            ? Texts.Keys.Where(name => name.EndsWith(extension))
            : _files.GetFiles(directory, extension, isRecursive);
    }

    public override FolderWatcher Watch() => _files.Watch();

    public override void Dispose() => _files.Dispose();

    protected override bool HasFile(string name) => Texts.ContainsKey(name) || !IsText(name) && _files.Exists(name);

    protected override byte[] ReadFile(string name)
    {
        if (Texts.TryGetValue(name, out string text))
            return Encoding.UTF8.GetBytes(text);

        return IsText(name) ? null : _files.Read(name);
    }
}
