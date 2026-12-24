using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama.Editor;

public sealed class GalleryOrder
{
    private readonly GalleryImages _images;
    private readonly Dictionary<string, string> _keys = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _titles = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(int Index, string Key, string Title)> _otherSettings = new();
    private readonly List<string> _files = new();

    public IReadOnlyList<string> Files => _files;

    public GalleryOrder(GalleryImages images, SettingsBlock block)
    {
        _images = images;

        foreach ((string key, SettingsEntry entry) in block.Entries)
        {
            if (images.FindFile(key) is string file && _keys.TryAdd(file, key))
            {
                _files.Add(file);
                _titles[file] = entry.Value;
            }
            else
            {
                _otherSettings.Add((_files.Count + _otherSettings.Count, key, entry.Value));
            }
        }

        _files.AddRange(images.Files.Where(file => !_keys.ContainsKey(file)));
    }

    public string GetTitle(string file) => _titles.GetValueOrDefault(file, "");

    public void SetTitle(string file, string title) => _titles[file] = title;

    public void Move(string file, int index)
    {
        _files.Remove(file);
        _files.Insert(index, file);
    }

    public void MoveNextTo(string file, string neighbor, bool isAfter)
    {
        if (file == neighbor)
            return;

        _files.Remove(file);
        _files.Insert(_files.IndexOf(neighbor) + (isAfter ? 1 : 0), file);
    }

    public IReadOnlyList<(string Key, string Title)> GetSettings()
    {
        List<(string Key, string Title)> settings = _files.Take(CountListed())
            .Select(file => (_keys.GetValueOrDefault(file) ?? _images.GetName(file), GetTitle(file)))
            .ToList();

        foreach ((int index, string key, string title) in _otherSettings)
            settings.Insert(Math.Min(index, settings.Count), (key, title));

        return settings;
    }

    private int CountListed()
    {
        Dictionary<string, int> usualOrder = _images.Files.Select((file, index) => (file, index)).ToDictionary(item => item.file, item => item.index, StringComparer.OrdinalIgnoreCase);
        int nextIndex = int.MaxValue;
        int count = _files.Count;

        while (count > 0 && GetTitle(_files[count - 1]) == "" && usualOrder.TryGetValue(_files[count - 1], out int index) && index < nextIndex)
        {
            nextIndex = index;
            count--;
        }

        return count;
    }
}
