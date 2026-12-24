namespace Diorama;

public sealed record TitleScreenConfig(string Background, string Logo, string Music)
{
    public static TitleScreenConfig From(SettingsBlock block)
    {
        block.CheckKeys("background", "logo", "music");

        return new TitleScreenConfig(
            block.GetText("background", null),
            block.GetText("logo", null),
            block.GetText("music", null)
        );
    }
}
