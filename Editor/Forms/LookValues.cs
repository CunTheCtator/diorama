using System.Collections.Generic;

namespace Diorama.Editor;

public static class LookValues
{
    public const string CharacterColor = "character";

    public static IReadOnlyDictionary<string, string> Read(InterfaceLook look, string block)
    {
        var values = new Dictionary<string, string>();

        switch (block)
        {
            case InterfaceLook.DialogueBoxBlock:
                AddDialogueBox(values, look.DialogueBox);
                break;
            case InterfaceLook.NamePlateBlock:
                AddNamePlate(values, look.NamePlate);
                break;
            case InterfaceLook.ButtonsBlock:
                AddButtons(values, look.Buttons);
                break;
            case InterfaceLook.HoveredButtonsBlock:
                AddButtons(values, look.HoveredButtons);
                break;
            case InterfaceLook.MenusBlock:
                AddMenus(values, look.Menus);
                break;
            case InterfaceLook.NovelPageBlock:
                AddNovelPage(values, look.NovelPage);
                break;
        }

        return values;
    }

    private static void AddDialogueBox(Dictionary<string, string> values, DialogueBoxLook look)
    {
        AddPanel(values, look.Panel);
        values["textColor"] = ColorField.ToHex(look.TextColor);
        values["shadow"] = Format(look.HasShadow);
        values["left"] = NumberText.Format(look.Left);
        values["right"] = NumberText.Format(look.Right);
        values["bottom"] = NumberText.Format(look.Bottom);
        values["lines"] = NumberText.Format(look.Lines);
        values["horizontalPadding"] = NumberText.Format(look.HorizontalPadding);
        values["verticalPadding"] = NumberText.Format(look.VerticalPadding);
    }

    private static void AddNamePlate(Dictionary<string, string> values, NamePlateLook look)
    {
        AddPanel(values, look.Panel);

        if (look.UsesCharacterColor)
        {
            values["color"] = null;
            values["bottomColor"] = null;
        }

        if (look.UsesCharacterBorder)
            values["border"] = null;

        values["textColor"] = look.ColorsText ? CharacterColor : look.TextColor is { } color ? ColorField.ToHex(color) : null;
        values["position"] = Format(look.Position);
        values["overlap"] = NumberText.Format(look.Overlap);
    }

    private static void AddButtons(Dictionary<string, string> values, ButtonLook look)
    {
        AddPanel(values, look.Panel);
        values["textColor"] = ColorField.ToHex(look.TextColor);
    }

    private static void AddMenus(Dictionary<string, string> values, MenuLook look)
    {
        values["color"] = ColorField.ToHex(look.Color);
        values["bottomColor"] = ColorField.ToHex(look.BottomColor);
        values["image"] = look.Image;
        values["textColor"] = ColorField.ToHex(look.TextColor);
        values["accentColor"] = ColorField.ToHex(look.AccentColor);
        values["shadeColor"] = ColorField.ToHex(look.ShadeColor);
        values["titleButtons"] = Format(look.TitleButtons);
    }

    private static void AddNovelPage(Dictionary<string, string> values, NovelPageLook look)
    {
        values["color"] = ColorField.ToHex(look.Color);
        values["opacity"] = NumberText.Format(look.Opacity);
        values["image"] = look.Image;
        values["textColor"] = ColorField.ToHex(look.TextColor);
        values["shadow"] = Format(look.HasShadow);
        values["left"] = NumberText.Format(look.Left);
        values["right"] = NumberText.Format(look.Right);
        values["top"] = NumberText.Format(look.Top);
        values["bottom"] = NumberText.Format(look.Bottom);
    }

    private static void AddPanel(Dictionary<string, string> values, PanelLook look)
    {
        values["color"] = ColorField.ToHex(look.Color);
        values["bottomColor"] = ColorField.ToHex(look.BottomColor);
        values["opacity"] = NumberText.Format(look.Opacity);
        values["bottomOpacity"] = NumberText.Format(look.BottomOpacity);
        values["border"] = ColorField.ToHex(look.BorderColor);
        values["borderOpacity"] = NumberText.Format(look.BorderOpacity);
        values["borderWidth"] = NumberText.Format(look.BorderWidth);
        values["corner"] = NumberText.Format(look.Corner);
        values["image"] = look.Image;
        values["slice"] = NumberText.Format(look.Slice);
    }

    private static string Format(bool value) => value ? "true" : "false";

    private static string Format(LookPosition position) => position.ToString().ToLowerInvariant();
}
