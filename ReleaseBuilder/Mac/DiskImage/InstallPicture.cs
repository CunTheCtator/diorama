using System;
using Microsoft.Xna.Framework;

namespace Diorama.ReleaseBuilder;

public sealed record InstallPicture(InterfaceLook Look, Picture Background)
{
    public const int IconSize = 128;

    public static readonly Point Size = new(660, 400);
    public static readonly Point AppPosition = new(180, 146);
    public static readonly Point ApplicationsPosition = new(480, 146);

    private const int Scale = 2;
    private const int ArrowCount = 3;
    private const int LabelTop = 72;
    private const int LineHeight = 17;
    private const float LabelFontSize = 15f;
    private const float MaxLineWidth = 146f;
    private const string Text = "Drag into Applications";

    private static readonly Rectangle Panel = new(40, 48, 580, 224);
    private static readonly Rectangle TextPanel = new(200, 304, 260, 48);
    private static readonly Point LabelSize = new(176, 26);
    private static readonly Point ArrowSize = new(16, 26);
    private static readonly Color LabelColor = new(122, 130, 200);

    public static InstallPicture Default { get; } =
        new(InterfaceLook.From(SettingsFile.Parse(Array.Empty<string>(), InterfaceLook.FileName)), null);

    public byte[] Create(string appName)
    {
        byte[] font = EmbeddedFile.TryRead(typeof(InterfaceLook).Assembly, "Fonts/LiberationSans-Bold.ttf");
        int lineCount = Canvas.MeasureText(appName, font, LabelFontSize) > MaxLineWidth ? 2 : 1;
        var canvas = new Canvas(Size.X * Scale, Size.Y * Scale);
        canvas.FillGradient(Look.Menus.Color, Look.Menus.BottomColor);

        if (Background is not null)
            canvas.DrawPicture(Background);

        canvas.DrawPanel(Enlarge(Panel), Look.DialogueBox.Panel, Scale);
        DrawLabel(canvas, AppPosition, lineCount);
        DrawLabel(canvas, ApplicationsPosition, 1);
        DrawArrows(canvas);
        DrawText(canvas, font);
        return TiffFile.Create(canvas.GetRgb(), canvas.Width, canvas.Height, 72 * Scale);
    }

    private static void DrawLabel(Canvas canvas, Point icon, int lineCount)
    {
        var look = new PanelLook
        {
            Color = Color.Lerp(LabelColor, Color.White, 0.06f),
            BottomColor = Color.Lerp(LabelColor, Color.Black, 0.06f),
            Opacity = 1f,
            BottomOpacity = 1f,
            BorderColor = Color.Lerp(LabelColor, Color.White, 0.55f),
            BorderOpacity = 1f,
            BorderWidth = 1f,
            Corner = PanelLook.FullyRound
        };

        var area = new Rectangle(
            icon.X - LabelSize.X / 2, icon.Y + LabelTop, LabelSize.X, LabelSize.Y + (lineCount - 1) * LineHeight);
        canvas.DrawPanel(Enlarge(area), look, Scale);
    }

    private void DrawArrows(Canvas canvas)
    {
        int left = (AppPosition.X + ApplicationsPosition.X - ArrowCount * ArrowSize.X - (ArrowCount - 1) * ArrowSize.X / 2) / 2;

        for (int index = 0; index < ArrowCount; index++)
        {
            canvas.DrawRightArrow(
                Enlarge(new Rectangle(left + index * ArrowSize.X * 3 / 2, AppPosition.Y - ArrowSize.Y / 2, ArrowSize.X, ArrowSize.Y)),
                Look.DialogueBox.TextColor,
                (index + 1f) / ArrowCount
            );
        }
    }

    private void DrawText(Canvas canvas, byte[] font)
    {
        canvas.DrawPanel(Enlarge(TextPanel), Look.Buttons.Panel, Scale);
        canvas.DrawCenteredText(Text, font, 20f * Scale, canvas.Width / 2, 335 * Scale, Look.Buttons.TextColor);
    }

    private static Rectangle Enlarge(Rectangle area)
    {
        return new Rectangle(area.X * Scale, area.Y * Scale, area.Width * Scale, area.Height * Scale);
    }
}
