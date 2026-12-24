using System;

namespace Diorama.Editor;

public static class LookPages
{
    private const string OwnColor = "own";
    private const string FirstOwnColor = "#ffffff";
    private const double LargestCorner = 150;
    private const double LargestBorder = 20;
    private const double MostLines = 10;

    public static LookPage[] Create() => new[]
    {
        CreateDialogueBox(),
        CreateNamePlate(),
        CreateButtons(InterfaceLook.ButtonsBlock, "Buttons"),
        CreateButtons(InterfaceLook.HoveredButtonsBlock, "Buttons, hovered"),
        CreateMenus(),
        CreateNovelPage()
    };

    private static LookPage CreateDialogueBox()
    {
        var page = new LookPage(InterfaceLook.DialogueBoxBlock, "Dialogue box");
        AddFill(page);
        AddBorder(page);
        page.AddGroup("Text");
        page.AddColor("Color", "textColor");
        page.AddSwitch("Shadow", "shadow");
        page.AddSlider("Lines", "lines", 1, MostLines);
        page.AddGroup("Position");
        page.AddNumbers(("Left", "left"), ("Right", "right"), ("Bottom", "bottom"), ("Text sides", "horizontalPadding"), ("Text top", "verticalPadding"));
        return page;
    }

    private static LookPage CreateNamePlate()
    {
        var page = new LookPage(InterfaceLook.NamePlateBlock, "Name plate");
        bool HasOwnFill() => page.HasNoImage() && page.Get("color") is not null;
        bool HasCharacterFill() => page.HasNoImage() && page.Get("color") is null;

        page.AddGroup("Fill");
        page.AddChoice("Color", "color", () => page.Get("color") is null ? LookValues.CharacterColor : OwnColor, choice =>
        {
            if (choice == OwnColor)
                page.Change(("color", ColorField.ToHex(new PanelLook().Color)));
            else
                page.Change(("color", null), ("bottomColor", null));
        }, page.HasNoImage, new Choice(LookValues.CharacterColor, "The character's color"), new Choice(OwnColor, "Same for everyone"));
        page.AddColor("Top color", "color", "opacity", HasOwnFill);
        page.AddColor("Bottom color", "bottomColor", "bottomOpacity", HasOwnFill);
        page.AddOpacity("Top opacity", "opacity", HasCharacterFill);
        page.AddOpacity("Bottom opacity", "bottomOpacity", HasCharacterFill);
        AddImage(page);

        page.AddGroup("Border");
        AddColorChoice(page, "Color", "border", HasCharacterFill, new Choice(null, "The character's color"));
        page.AddColor("Border color", "border", "borderOpacity", () => page.HasNoImage() && page.Get("border") is not null);
        page.AddOpacity("Opacity", "borderOpacity", () => page.HasNoImage() && page.Get("border") is null);
        AddShape(page);

        page.AddGroup("Text");
        AddColorChoice(page, "Color", "textColor", null, new Choice(null, "White or dark, whichever is readable"), new Choice(LookValues.CharacterColor, "The character's color"));
        page.AddColor("Text color", "textColor", isShown: () => page.Get("textColor") is not (null or LookValues.CharacterColor));

        page.AddGroup("Position");
        page.AddPosition("Side", "position");
        page.AddSlider("Overlap with the box", "overlap", 0, 1, step: 0.05);
        return page;
    }

    private static LookPage CreateButtons(string block, string name)
    {
        var page = new LookPage(block, name);
        AddFill(page);
        AddBorder(page);
        page.AddGroup("Text");
        page.AddColor("Color", "textColor");
        return page;
    }

    private static LookPage CreateMenus()
    {
        var page = new LookPage(InterfaceLook.MenusBlock, "Menus");
        page.AddGroup("Background");
        page.AddColor("Top color", "color", isShown: page.HasNoImage);
        page.AddColor("Bottom color", "bottomColor", isShown: page.HasNoImage);
        page.AddImage("Image instead");
        page.AddGroup("Colors");
        page.AddColor("Text", "textColor");
        page.AddColor("Auto and Skip when on", "accentColor");
        page.AddColor("Shade over the game", "shadeColor");
        page.AddGroup("Title screen");
        page.AddPosition("Buttons", "titleButtons");
        return page;
    }

    private static LookPage CreateNovelPage()
    {
        var page = new LookPage(InterfaceLook.NovelPageBlock, "Novel page");
        page.AddGroup("Background");
        page.AddColor("Color", "color", "opacity", page.HasNoImage);
        page.AddOpacity("Opacity", "opacity", page.HasImage);
        page.AddImage("Image instead");
        page.AddGroup("Text");
        page.AddColor("Color", "textColor");
        page.AddSwitch("Shadow", "shadow");
        page.AddGroup("Position");
        page.AddNumbers(("Left", "left"), ("Right", "right"), ("Top", "top"), ("Bottom", "bottom"));
        return page;
    }

    private static void AddFill(LookPage page)
    {
        page.AddGroup("Fill");
        page.AddColor("Top color", "color", "opacity", page.HasNoImage);
        page.AddColor("Bottom color", "bottomColor", "bottomOpacity", page.HasNoImage);
        AddImage(page);
    }

    private static void AddImage(LookPage page)
    {
        page.AddImage("Image instead");
        page.AddSlice("Image edges", "Outer pixels that keep their size when the image is stretched");
    }

    private static void AddBorder(LookPage page)
    {
        page.AddGroup("Border");
        page.AddColor("Color", "border", "borderOpacity", page.HasNoImage);
        AddShape(page);
    }

    private static void AddShape(LookPage page)
    {
        page.AddSlider("Width", "borderWidth", 0, LargestBorder, page.HasNoImage);
        page.AddSlider("Rounded corners", "corner", 0, LargestCorner, page.HasNoImage, fullValue: PanelLook.FullyRound);
    }

    private static void AddColorChoice(LookPage page, string label, string key, Func<bool> isShown, params Choice[] fixedChoices)
    {
        page.AddChoice(
            label,
            key,
            () => page.Get(key) is null or LookValues.CharacterColor ? page.Get(key) : OwnColor,
            choice => page.Change((key, choice == OwnColor ? FirstOwnColor : choice)),
            isShown,
            [.. fixedChoices, new Choice(OwnColor, "Same for everyone")]);
    }
}
