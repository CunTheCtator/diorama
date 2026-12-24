using System;
using FontStashSharp;

namespace Diorama;

public sealed class GameFonts : IDisposable
{
    private readonly FontSystem _regular;
    private readonly FontSystem _bold;

    public bool HasBold => _bold is not null;

    public GameFonts(FontSystem regular, FontSystem bold)
    {
        _regular = regular;
        _bold = bold;
    }

    public SpriteFontBase GetFont(float size) => _regular.GetFont(size);

    public SpriteFontBase GetFont(float size, bool isBold) => (isBold ? _bold ?? _regular : _regular).GetFont(size);

    public void Dispose()
    {
        _regular.Dispose();
        _bold?.Dispose();
    }
}
