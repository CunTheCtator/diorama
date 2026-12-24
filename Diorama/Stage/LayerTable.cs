using System.Collections.Generic;

namespace Diorama;

public sealed class LayerTable
{
    private readonly Dictionary<string, string> _layers = new();

    public IReadOnlyDictionary<string, string> All => _layers;

    public string Find(string character) => _layers.GetValueOrDefault(character);

    public void Set(string character, string layer) => _layers[character] = layer;

    public void Remove(string character) => _layers.Remove(character);

    public void Clear() => _layers.Clear();

    public void Replace(IReadOnlyDictionary<string, string> layers)
    {
        _layers.Clear();

        foreach ((string character, string layer) in layers)
            _layers[character] = layer;
    }
}
