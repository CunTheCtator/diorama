using System;
using System.Collections.Generic;
using System.Linq;
using Diorama;

public sealed record LostItem(
    string Id, string Name, string Tag, [FileIn("images/items")] string Picture, int X, int Y);

[PluginId("lostProperty")]
public sealed class LostProperty : Plugin
{
    [Data("items")] private IReadOnlyDictionary<string, LostItem> _items;
    [Saved("readTags")] private List<LostItem> _readTags = new();

    public bool HasReadTags => _readTags.Count > 0;

    [Value("tagsRead")]
    public int TagsRead => _readTags.Count;

    [Value("tagCount")]
    public int TagCount => _items.Count;

    [Function("hasRead")]
    public bool HasRead(LostItem item) => _readTags.Contains(item);

    [Command("searchShelf")]
    public void SearchShelf(Variable picked)
    {
        ShowScreen(new ShelfScreen(_items.Values.ToList(), ReadTag, item => picked.Set(item.Id)));
    }

    [QuickBarButton("Tags", ShowWhen = nameof(HasReadTags))]
    public void ShowTags()
    {
        ShowMenu("Tags read", _readTags, item => item.Name, item => ShowScreen(new TagScreen(item)));
    }

    [TextTag("item")]
    public string ShowItem(LostItem item) => $"{{b}}{item.Name}{{/b}}";

    private void ReadTag(LostItem item)
    {
        if (!_readTags.Contains(item))
            _readTags.Add(item);
    }
}

public abstract class ItemScreen : PluginScreen
{
    protected void AddItemCard(LostItem item)
    {
        AddShade(0.8f);
        AddImage($"images/items/{item.Picture}", 750, 150, 420, 340);
        AddText(item.Name, 960, 530, size: 60f, isCentered: true);
        AddText(item.Tag, 960, 630, size: 40f, width: 1000, isCentered: true);
    }
}

public sealed class ShelfScreen : ItemScreen
{
    private readonly IReadOnlyList<LostItem> _items;
    private readonly Action<LostItem> _read;
    private readonly Action<LostItem> _pick;

    public ShelfScreen(IReadOnlyList<LostItem> items, Action<LostItem> read, Action<LostItem> pick)
    {
        _items = items;
        _read = read;
        _pick = pick;
    }

    public override void Open() => ShowShelf();

    private void ShowShelf() => AddShelf(ShowTag);

    private void AddShelf(Action<LostItem> click)
    {
        Clear();
        AddImage("images/interface/shelf", 0, 0, 1920, 1080);

        foreach (LostItem item in _items)
            AddImage($"images/items/{item.Picture}", item.X, item.Y, 420, 340, click is null ? null : () => click(item));
    }

    private void ShowTag(LostItem item)
    {
        _read(item);
        AddShelf(null);
        AddItemCard(item);
        AddButton("Take it to the counter", 380, 860, () => Pick(item), width: 560);
        AddButton("Put it back", 980, 860, ShowShelf, width: 560);
    }

    private void Pick(LostItem item)
    {
        _pick(item);
        Finish();
    }
}

public sealed class TagScreen : ItemScreen
{
    private readonly LostItem _item;

    public override bool IsOverlay => true;

    public override bool ClosesOnEscape => true;

    public TagScreen(LostItem item)
    {
        _item = item;
    }

    public override void Open()
    {
        AddItemCard(_item);
        AddButton("Back", 680, 860, Finish, width: 560);
    }
}
