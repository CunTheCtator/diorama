using System;
using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed record InterfaceLook(
    DialogueBoxLook DialogueBox,
    NamePlateLook NamePlate,
    ButtonLook Buttons,
    ButtonLook HoveredButtons,
    MenuLook Menus,
    NovelPageLook NovelPage
)
{
    public const string FileName = "look.cdio";
    public const string DialogueBoxBlock = "dialogueBox";
    public const string NamePlateBlock = "namePlate";
    public const string ButtonsBlock = "buttons";
    public const string HoveredButtonsBlock = "hoveredButtons";
    public const string MenusBlock = "menus";
    public const string NovelPageBlock = "novelPage";

    public IEnumerable<string> Images => new[]
    {
        DialogueBox.Panel.Image,
        NamePlate.Panel.Image,
        Buttons.Panel.Image,
        HoveredButtons.Panel.Image,
        Menus.Image,
        NovelPage.Image
    }.Where(image => image is not null).Distinct();

    public static InterfaceLook Load(GameFiles files)
    {
        return From(SettingsFile.Parse(files.ReadLines(FileName) ?? Array.Empty<string>(), FileName));
    }

    public static InterfaceLook From(SettingsFile file)
    {
        file.Root.CheckKeys();
        file.CheckBlocks(DialogueBoxBlock, NamePlateBlock, ButtonsBlock, HoveredButtonsBlock, MenusBlock, NovelPageBlock);

        SettingsBlock buttonBlock = file.GetBlock(ButtonsBlock);
        ButtonLook buttons = ButtonLook.From(buttonBlock);

        return new InterfaceLook(
            DialogueBoxLook.From(file.GetBlock(DialogueBoxBlock)),
            NamePlateLook.From(file.GetBlock(NamePlateBlock)),
            buttons,
            ButtonLook.HoveredFrom(file.GetBlock(HoveredButtonsBlock), buttonBlock, buttons),
            MenuLook.From(file.GetBlock(MenusBlock)),
            NovelPageLook.From(file.GetBlock(NovelPageBlock))
        );
    }

    public static string GetImagePath(AliasTable aliases, string name) => aliases.Resolve(name, $"images/interface/{name}.png");
}
