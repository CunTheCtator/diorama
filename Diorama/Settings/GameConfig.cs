using System.Collections.Generic;

namespace Diorama;

public sealed record GameConfig(
    string Title,
    string StartLabel,
    string Version,
    string Icon,
    float FadeSeconds,
    float MusicFadeSeconds,
    float TextSpeed,
    string Font,
    string BoldFont,
    float FontSize,
    TitleScreenConfig TitleScreen,
    IReadOnlyDictionary<string, object> Globals
)
{
    public const string DefaultVersion = "1.0.0";
    public const float DefaultFadeSeconds = 1f;
    public const float DefaultMusicFadeSeconds = 5f;
    public const float DefaultTextSpeed = 45f;
    public const float DefaultFontSize = 38f;

    public float MusicStopSeconds => MusicFadeSeconds / 2f;

    public string GetLogoPath(AliasTable aliases) => GetImagePath(aliases, TitleScreen.Logo);

    public string GetIconPath(AliasTable aliases) => GetImagePath(aliases, Icon ?? TitleScreen.Logo);

    public static GameConfig From(SettingsFile file)
    {
        file.Root.CheckKeys("title", "start", "version", "icon", "fade", "musicFade", "textSpeed", "font", "boldFont", "fontSize");
        file.CheckBlocks("titleScreen", "globals");

        return new GameConfig(
            file.Root.GetText("title"),
            file.Root.GetText("start"),
            file.Root.GetText("version", DefaultVersion),
            file.Root.GetText("icon", null),
            file.Root.GetNumber("fade", DefaultFadeSeconds),
            file.Root.GetNumber("musicFade", DefaultMusicFadeSeconds),
            file.Root.GetNumber("textSpeed", DefaultTextSpeed),
            file.Root.GetText("font", null),
            file.Root.GetText("boldFont", null),
            file.Root.GetPositiveNumber("fontSize", DefaultFontSize),
            TitleScreenConfig.From(file.GetBlock("titleScreen")),
            file.GetBlock("globals").GetVariables()
        );
    }

    private static string GetImagePath(AliasTable aliases, string name)
    {
        return name is null ? null : aliases.Resolve(name, $"images/{name}.png");
    }
}
