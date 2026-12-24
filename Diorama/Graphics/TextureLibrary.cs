using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public sealed class TextureLibrary : IDisposable
{
    private const char LayerSeparator = '|';

    private readonly GraphicsDevice _graphicsDevice;
    private readonly GameFiles _files;
    private readonly Dictionary<string, Texture2D> _textures = new();
    private readonly List<Texture2D> _outdatedTextures = new();
    private readonly Dictionary<string, Point> _checkedSizes = new();

    public int Count => _textures.Count;

    public TextureLibrary(GraphicsDevice graphicsDevice, GameFiles files)
    {
        _graphicsDevice = graphicsDevice;
        _files = files;
    }

    public Texture2D Get(string relativePath)
    {
        if (!_textures.TryGetValue(relativePath, out Texture2D texture))
        {
            texture = LoadLayers(relativePath);
            texture.Name = relativePath;
            _textures.Add(relativePath, texture);
        }

        return texture;
    }

    public void Forget(string changedFile)
    {
        foreach (string path in FindUsers(GameFiles.Normalize(changedFile)))
        {
            _outdatedTextures.Add(_textures[path]);
            _textures.Remove(path);
        }
    }

    public void Check(string relativePath)
    {
        string[] layers = GetLayers(relativePath);

        foreach (string layer in layers)
        {
            if (_checkedSizes.ContainsKey(layer))
                continue;

            using Texture2D texture = Load(layer);
            _checkedSizes.Add(layer, new Point(texture.Width, texture.Height));
        }

        foreach (string layer in layers)
            CheckLayerSize(layers[0], _checkedSizes[layers[0]], layer, _checkedSizes[layer]);
    }

    public static string JoinLayers(IEnumerable<string> paths) => string.Join(LayerSeparator, paths);

    public Texture2D LoadThumbnail(string relativePath, Point size)
    {
        using Texture2D texture = Load(relativePath);
        using var spriteBatch = new SpriteBatch(_graphicsDevice);
        using var half = new RenderTarget2D(_graphicsDevice, size.X * 2, size.Y * 2);
        var thumbnail = new RenderTarget2D(_graphicsDevice, size.X, size.Y);

        DrawInto(spriteBatch, texture, GetCenter(texture.Bounds, size), half);
        DrawInto(spriteBatch, half, half.Bounds, thumbnail);
        _graphicsDevice.SetRenderTarget(null);

        return thumbnail;
    }

    private void DrawInto(SpriteBatch spriteBatch, Texture2D image, Rectangle source, RenderTarget2D target)
    {
        _graphicsDevice.SetRenderTarget(target);
        _graphicsDevice.Clear(Color.Black);
        spriteBatch.Begin(blendState: StageBlend.State, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(image, target.Bounds, source, Color.White);
        spriteBatch.End();
    }

    private static Rectangle GetCenter(Rectangle image, Point shape)
    {
        int width = Math.Min(image.Width, Math.Max(1, image.Height * shape.X / shape.Y));
        int height = Math.Min(image.Height, Math.Max(1, image.Width * shape.Y / shape.X));

        return new Rectangle((image.Width - width) / 2, (image.Height - height) / 2, width, height);
    }

    private string[] FindUsers(string file)
    {
        return _textures.Keys.Where(path => GetLayers(path).Any(layer => GameFiles.Normalize(layer) == file)).ToArray();
    }

    private Texture2D LoadLayers(string relativePath)
    {
        string[] layers = GetLayers(relativePath);

        if (layers.Length == 1)
            return Load(relativePath);

        Texture2D[] textures = layers.Select(Get).ToArray();
        var size = new Point(textures[0].Width, textures[0].Height);

        for (int index = 1; index < layers.Length; index++)
            CheckLayerSize(layers[0], size, layers[index], new Point(textures[index].Width, textures[index].Height));

        return LayerMixer.Combine(_graphicsDevice, textures);
    }

    public static string DescribeMissing(string path) => $"The image '{path}' doesn't exist.";

    public static string[] GetLayers(string relativePath) => relativePath.Split(LayerSeparator);

    private static void CheckLayerSize(string firstPath, Point firstSize, string path, Point size)
    {
        if (size != firstSize)
        {
            throw new GameFileException(
                $"The layers '{firstPath}' ({firstSize.X} x {firstSize.Y}) and '{path}' ({size.X} x {size.Y}) need to have the same size.");
        }
    }

    private Texture2D Load(string relativePath)
    {
        byte[] content = _files.Read(relativePath)
            ?? throw new GameFileException(DescribeMissing(relativePath));

        try
        {
            using var stream = new MemoryStream(content);
            return Texture2D.FromStream(_graphicsDevice, stream);
        }
        catch (Exception)
        {
            throw new GameFileException($"The image '{relativePath}' can't be read. Is it a real PNG file?");
        }
    }

    public void Dispose()
    {
        foreach (Texture2D texture in _textures.Values.Concat(_outdatedTextures))
            texture.Dispose();

        _textures.Clear();
    }
}
