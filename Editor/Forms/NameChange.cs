using System.Collections.Generic;
using System.Linq;
using AvaloniaEdit.Document;

namespace Diorama.Editor;

public abstract class NameChange
{
    private readonly List<NameUses> _uses = new();

    protected NovelFolder Novel { get; }

    public string OldName { get; }
    public IReadOnlyList<NameUses> Uses => _uses;
    public IReadOnlyList<string> PluginUses { get; protected init; }
    public virtual string Folder => null;
    public abstract string Note { get; }

    protected NameChange(NovelFolder novel, string oldName)
    {
        Novel = novel;
        OldName = oldName;
    }

    public abstract string FindProblem(string name);

    public virtual string FindWarning(string name) => null;

    public virtual void Apply(string name)
    {
        foreach (IGrouping<NovelFile, NameUses> uses in _uses.GroupBy(uses => uses.File))
        {
            TextDocument document = uses.Key.Document;

            using (document.RunUpdate())
            {
                foreach (int offset in uses.SelectMany(item => item.Offsets).Distinct().OrderDescending())
                    document.Replace(offset, OldName.Length, name);

                FinishFile(uses.Key, name);
            }

            document.UndoStack.ClearAll();
        }
    }

    protected virtual void FinishFile(NovelFile file, string name)
    {
    }

    protected void AddUses(IEnumerable<NameUses> uses) => _uses.AddRange(uses.Where(item => item.Offsets.Count > 0));

    protected IReadOnlyList<string> FindPluginUses(IEnumerable<ScriptNameFinder> scripts, IReadOnlyList<string> plugins)
    {
        return scripts.SelectMany(script => script.PluginCommands).Concat(plugins).ToArray();
    }
}
