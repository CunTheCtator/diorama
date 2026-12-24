using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

internal static class PluginImages
{
    public static string FindPath(DioramaEngine engine, string name)
    {
        if (IsBackground(name))
            return engine.FindBackground(name);

        return Path.HasExtension(name) ? name : name + ".png";
    }

    public static Vector2 GetSize(string name, Texture2D texture, float? width, float? height)
    {
        if (IsBackground(name) && width is null && height is null)
            return DioramaEngine.StageSize.ToVector2();

        float shape = texture.Width / (float)texture.Height;
        float shownWidth = width ?? height * shape ?? texture.Width;
        return new Vector2(shownWidth, height ?? shownWidth / shape);
    }

    private static bool IsBackground(string name) => !name.Contains('/');
}
