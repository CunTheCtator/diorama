using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class TextLayout
{
    private const float ItalicSlant = 0.2f;
    private const float DrawnBoldness = 0.03f;

    private static readonly Color ShadowColor = Color.Black * 0.6f;
    private static readonly Vector2 ShadowOffset = new(2f, 2f);

    private readonly GameFonts _fonts;
    private readonly float _fontSize;
    private readonly StyledText _text;
    private readonly List<Line> _lines = new();
    private readonly bool _hasEffects;

    public Point Size { get; }

    public TextLayout(GameFonts fonts, float fontSize, StyledText text, float maxWidth)
    {
        _fonts = fonts;
        _fontSize = fontSize;
        _text = text;
        _hasEffects = text.Runs.Any(run => run.Look.Effects.Count > 0);

        float top = 0f;

        foreach ((int start, int end) in LineBreaker.Split(text.Characters, maxWidth, Measure))
        {
            Line line = CreateLine(start, end, top);
            _lines.Add(line);
            top += line.Height;
        }

        Size = new Point((int)MathF.Ceiling(_lines.Max(line => line.Width)), (int)MathF.Ceiling(top));
    }

    public Vector2 GetEnd(int characterCount)
    {
        Line line = _lines.FindLast(line => line.Start < characterCount) ?? _lines[0];
        float width = Measure(line.Start, Math.Clamp(characterCount, line.Start, line.End));

        return new Vector2(width, line.Top + line.Baseline);
    }

    public void Draw(
        SpriteBatch spriteBatch,
        Vector2 position,
        Color color,
        int characterCount = int.MaxValue,
        bool hasShadow = false,
        bool isCentered = false)
    {
        IReadOnlyDictionary<int, Letter> letters = _hasEffects ? ApplyEffects(color, characterCount) : null;
        Begin(spriteBatch, Matrix.Identity);

        foreach (Line line in _lines)
            DrawLine(spriteBatch, line, position, color, characterCount, letters, hasShadow, isCentered, isItalic: false);

        spriteBatch.End();

        foreach (Line line in _lines.Where(line => line.Segments.Exists(segment => segment.Look.IsItalic)))
        {
            Begin(spriteBatch, SlantAround(position.Y + line.Top + line.Height));
            DrawLine(spriteBatch, line, position, color, characterCount, letters, hasShadow, isCentered, isItalic: true);
            spriteBatch.End();
        }
    }

    private void DrawLine(
        SpriteBatch spriteBatch,
        Line line,
        Vector2 position,
        Color color,
        int characterCount,
        IReadOnlyDictionary<int, Letter> letters,
        bool hasShadow,
        bool isCentered,
        bool isItalic)
    {
        float left = isCentered ? MathF.Floor(position.X - line.Width / 2f) : position.X;

        foreach (Segment segment in line.Segments)
        {
            string text = GetShownText(segment, characterCount);

            if (segment.Look.IsItalic != isItalic || text.Length == 0)
                continue;

            var segmentPosition = new Vector2(left + segment.Left, position.Y + line.Top + line.Baseline - segment.Baseline);

            if (letters?.ContainsKey(segment.Start) == true)
            {
                DrawLetters(spriteBatch, segment, segmentPosition, letters, color.A / 255f, hasShadow);
                continue;
            }

            Color textColor = segment.Look.Color is Color ownColor ? ownColor * (color.A / 255f) : color;

            if (hasShadow)
                DrawSegment(spriteBatch, segment, text, segmentPosition + ShadowOffset, ShadowColor * (color.A / 255f));

            DrawSegment(spriteBatch, segment, text, segmentPosition, textColor);
        }
    }

    private void DrawSegment(SpriteBatch spriteBatch, Segment segment, string text, Vector2 position, Color color)
    {
        spriteBatch.DrawString(segment.Font, text, position, color);

        if (segment.Look.IsBold && !_fonts.HasBold)
            spriteBatch.DrawString(segment.Font, text, position + new Vector2(_fontSize * segment.Look.Size * DrawnBoldness, 0f), color);
    }

    private void DrawLetters(
        SpriteBatch spriteBatch, Segment segment, Vector2 position, IReadOnlyDictionary<int, Letter> letters, float opacity, bool hasShadow)
    {
        LetterPlace[] shown = segment.Letters.Where(place => letters.ContainsKey(place.Start)).ToArray();

        if (hasShadow)
        {
            foreach (LetterPlace place in shown)
                DrawLetter(spriteBatch, segment, place, letters[place.Start], position + ShadowOffset, ShadowColor, opacity);
        }

        foreach (LetterPlace place in shown)
            DrawLetter(spriteBatch, segment, place, letters[place.Start], position, letters[place.Start].Color, opacity);
    }

    private void DrawLetter(
        SpriteBatch spriteBatch, Segment segment, LetterPlace place, Letter letter, Vector2 position, Color color, float opacity)
    {
        var center = new Vector2(place.Width / 2f, segment.Font.LineHeight / 2f);
        Vector2 letterPosition = position + new Vector2(place.Left, 0f) + center + letter.Offset;
        Color letterColor = color * (opacity * Math.Clamp(letter.Opacity, 0f, 1f));

        spriteBatch.DrawString(segment.Font, place.Text, letterPosition, letterColor, 0f, center, new Vector2(letter.Scale));

        if (segment.Look.IsBold && !_fonts.HasBold)
        {
            letterPosition.X += _fontSize * segment.Look.Size * DrawnBoldness;
            spriteBatch.DrawString(segment.Font, place.Text, letterPosition, letterColor, 0f, center, new Vector2(letter.Scale));
        }
    }

    private IReadOnlyDictionary<int, Letter> ApplyEffects(Color color, int characterCount)
    {
        var letters = new Dictionary<int, Letter>();
        var affected = new Dictionary<LetterEffect, List<Letter>>();
        Color opaqueColor = color.A == 0 ? color : new Color(color.ToVector4() * (255f / color.A));

        foreach (Segment segment in _lines.SelectMany(line => line.Segments).Where(segment => segment.Look.Effects.Any(effect => effect.IsActive)))
        {
            foreach (LetterPlace place in segment.Letters.TakeWhile(place => place.Start + place.Text.Length <= characterCount))
            {
                var letter = new Letter(place.Text, segment.Look.Color ?? opaqueColor);
                letters.Add(place.Start, letter);

                foreach (LetterEffect effect in segment.Look.Effects)
                {
                    if (!affected.TryAdd(effect, new List<Letter> { letter }))
                        affected[effect].Add(letter);
                }
            }
        }

        foreach ((LetterEffect effect, List<Letter> own) in affected)
            effect.Apply(own);

        return letters;
    }

    private static IReadOnlyList<LetterPlace> FindLetters(int start, string text, SpriteFontBase font)
    {
        var places = new List<LetterPlace>();

        for (int index = 0; index < text.Length;)
        {
            int length = StringInfo.GetNextTextElementLength(text, index);
            string letter = text.Substring(index, length);
            float right = font.MeasureString(text[..(index + length)]).X;
            float width = font.MeasureString(letter).X;
            places.Add(new LetterPlace(start + index, letter, right - width, width));
            index += length;
        }

        return places;
    }

    private static string GetShownText(Segment segment, int characterCount)
    {
        int length = Math.Clamp(characterCount - segment.Start, 0, segment.Text.Length);

        if (length > 0 && char.IsHighSurrogate(segment.Text[length - 1]))
            length--;

        return segment.Text[..length];
    }

    private Line CreateLine(int start, int end, float top)
    {
        var segments = new List<Segment>();
        float left = 0f;

        foreach ((int partStart, string text, TextLook look) in GetParts(start, end))
        {
            SpriteFontBase font = GetFont(look);
            segments.Add(new Segment(partStart, text, look, font, left, GetBaseline(font))
            {
                Letters = look.Effects.Count > 0 ? FindLetters(partStart, text, font) : Array.Empty<LetterPlace>()
            });
            left += font.MeasureString(text).X;
        }

        SpriteFontBase normalFont = GetFont(TextLook.Normal);
        float baseline = segments.Select(segment => segment.Baseline).DefaultIfEmpty(GetBaseline(normalFont)).Max();
        float belowBaseline = segments
            .Select(segment => segment.Font.LineHeight - segment.Baseline)
            .DefaultIfEmpty(normalFont.LineHeight - GetBaseline(normalFont))
            .Max();

        return new Line(start, end, segments, top, baseline + belowBaseline, baseline, Measure(start, end));
    }

    private float Measure(int start, int end)
    {
        return GetParts(start, end).Sum(part => GetFont(part.Look).MeasureString(part.Text).X);
    }

    private IEnumerable<(int Start, string Text, TextLook Look)> GetParts(int start, int end)
    {
        foreach (TextRun run in _text.Runs)
        {
            int partStart = Math.Max(start, run.Start);
            int partEnd = Math.Min(end, run.End);

            if (partStart < partEnd)
                yield return (partStart, _text.Characters[partStart..partEnd].TrimEnd('\n'), run.Look);
        }
    }

    private SpriteFontBase GetFont(TextLook look) => _fonts.GetFont(_fontSize * look.Size, look.IsBold);

    private static float GetBaseline(SpriteFontBase font) => font.TextBounds("x", Vector2.Zero).Y2;

    private static void Begin(SpriteBatch spriteBatch, Matrix transform)
    {
        spriteBatch.Begin(
            blendState: BlendState.AlphaBlend,
            samplerState: SamplerState.LinearClamp,
            transformMatrix: transform
        );
    }

    private static Matrix SlantAround(float baseline)
    {
        Matrix slant = Matrix.Identity;
        slant.M21 = -ItalicSlant;
        slant.M41 = ItalicSlant * baseline;
        return slant;
    }

    private sealed record Line(int Start, int End, List<Segment> Segments, float Top, float Height, float Baseline, float Width);

    private sealed record Segment(int Start, string Text, TextLook Look, SpriteFontBase Font, float Left, float Baseline)
    {
        public IReadOnlyList<LetterPlace> Letters { get; init; }
    }

    private readonly record struct LetterPlace(int Start, string Text, float Left, float Width);
}
