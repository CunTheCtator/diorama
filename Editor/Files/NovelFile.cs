using System.IO;
using AvaloniaEdit.Document;

namespace Diorama.Editor;

public sealed class NovelFile
{
    private readonly string _folder;

    private string _savedText;

    public string Path { get; private set; }
    public string Name => _folder + System.IO.Path.GetFileName(Path);
    public bool IsScript => Path.EndsWith(".dio");
    public bool IsPlugin => Path.EndsWith(".cs");
    public bool IsPluginContent => _folder.Length > 0;
    public bool IsDraft { get; private set; }
    public TextDocument Document { get; }
    public string Text => Document.Text;
    public bool IsModified => Text != _savedText;
    public bool IsChangedOnDisk => File.Exists(Path) ? IsDraft || File.ReadAllText(Path) != _savedText : !IsDraft;

    public NovelFile(string path, string folder = "") : this(path, folder, File.ReadAllText(path))
    {
    }

    private NovelFile(string path, string folder, string text)
    {
        Path = path;
        _folder = folder;
        _savedText = text;
        Document = new TextDocument(text);
    }

    public static NovelFile CreateDraft(string path, string folder, string text) => new(path, folder, text) { IsDraft = true };

    public void Save()
    {
        string text = Text;
        string temporaryPath = Path + ".tmp";
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
        File.WriteAllText(temporaryPath, text);
        File.Move(temporaryPath, Path, overwrite: true);
        _savedText = text;
        IsDraft = false;
    }

    public void Rename(string path)
    {
        File.Move(Path, path);
        Path = path;
    }

    public void Reload()
    {
        _savedText = File.ReadAllText(Path);
        Document.Text = _savedText;
    }
}
