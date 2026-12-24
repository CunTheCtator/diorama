# Plugins (C#)

## Basics

A plugin is a public class that inherits from `Plugin`, in a `.cs` file in `game/plugins/`. The engine finds it by itself and creates it; the class needs a constructor without parameters. Attributes connect its methods and fields to the novel.

```csharp
using Diorama;

public sealed class Greeting : Plugin
{
    [Command("greet")]
    public void Greet(string name) => ShowNotice($"Hello, {name}!");
}
```

In a script: `@greet Taavi`

- The code is C# 13 on .NET 9 with the engine and MonoGame. **There are no implicit usings**, so write `using System;`, `using System.Collections.Generic;`, `using System.Linq;` and so on as needed. Colors, vectors and `Keys` are in `Microsoft.Xna.Framework` and `Microsoft.Xna.Framework.Input`.
- NuGet packages can't be added; a ready-made `.dll` can be put into `game/plugins/`.
- All `.cs` files are compiled together, so class names are unique across them.
- The plugin's ID is the class name, or the one in `[PluginId("inventory")]`. Saves and the content folder are named after it, so give a plugin that saves something a `[PluginId]`; then the class can be renamed later.
- Methods with an attribute are public and not static. Fields can be private.
- A changed plugin needs a restart of the game.

Available in every plugin: `Engine`, `ShowNotice(text)`, `ShowMenu(...)`, `ShowScreen(screen)`, `Get<OtherPlugin>()`, and in commands that take time `Wait`, `WaitForClick`, `NextFrame`, `PickFromMenu`.

It can also override `Load()` (once, at startup), `Reset()` (before a new game or a load, and on returning to the title screen), `Update(float seconds)` and `Dispose()`. Prefer the attributes where one fits.

## Commands

Parameters are the command's arguments in order. A parameter with a default value becomes a `#` option with its name.

```csharp
using Diorama;

public enum Mood { Calm, Angry }

public sealed class CommandExamples : Plugin
{
    [Command("rate")]
    public void Rate(CharacterProfile character, [Range(1, 5)] int stars, Mood mood = Mood.Calm, bool isSecret = false)
    {
        if (!isSecret)
            ShowNotice($"{character.DisplayName}: {stars} ({mood})");
    }

    [Command("roll")]
    public void Roll(Variable result, [Range(2, 100)] int sides = 6)
    {
        result.Set(System.Random.Shared.Next(sides) + 1);
    }
}
```

In a script: `@rate taavi 4 #mood angry #isSecret` and `@roll luck #sides 20`, after which `luck` is a variable.

- Types: `string`, `int`, `float`, `double`, `bool`, enums, `CharacterProfile`, `[Data]` records, `Variable`, and arrays of these. An array has to be the last argument and takes all remaining values.
- Limits: `[Range(1, 99)]`, `[OneOf("up", "down")]`, `[FileIn("images/items")]` (a file's name without its extension). Use them, because then mistakes in scripts are found while typing.
- Enum values are written with a small first letter in scripts: `veryAngry`.
- For a mistake only the running game can see, throw `new CommandException("The bag is full.")`; it is shown with the script line.

## Commands that take time

A command that returns `Task` can wait, and the script goes on when it's done.

```csharp
using System.Threading.Tasks;
using Diorama;

public sealed class Countdown : Plugin
{
    [Command("countdown")]
    public async Task Count([Range(1, 60)] int seconds)
    {
        for (int left = seconds; left > 0; left--)
        {
            ShowNotice(left.ToString());
            await Wait(1f);
        }
    }
}
```

- `await Wait(seconds)`, `await WaitForClick()`, `float seconds = await NextFrame()`, and `await PickFromMenu(title, items, item => text)`, which gives the item picked.
- Use these instead of `Task.Delay`, since they stop during the pause menu and hurry while the player skips.
- They only work inside such a command. Buttons, keys, events and functions can't wait, and `async void` is refused.

## Values that are saved

Without one of these attributes a field is not part of saves, and it carries over into the next game, which causes bugs that are hard to find.

| Attribute | Kept |
|---|---|
| `[Saved("name")]` | in every save; goes back to its starting value for a new game |
| `[Global("name")]` | for all playthroughs |
| `[Setting("Text for the player")]` | as a row on the settings screen: a `bool`, an enum, or an `int`/`float` with `[Range]` |

```csharp
using System.Collections.Generic;
using Diorama;

[PluginId("journal")]
public sealed class Journal : Plugin
{
    [Saved("notes")] private List<string> _notes = new();
    [Global("timesOpened")] private int _timesOpened;
    [Setting("Show journal notices")] private bool _showsNotices = true;

    [Command("note")]
    public void AddNote(string text)
    {
        _notes.Add(text);

        if (_showsNotices)
            ShowNotice("New note");
    }

    [Value("noteCount")]
    public int NoteCount => _notes.Count;

    [Command("countOpening")]
    public void CountOpening() => _timesOpened++;
}
```

Texts, numbers, `bool`, enums, dates, characters, `[Data]` records, images, lists, sets, dictionaries and records of these can be saved. The name in the attribute stays the same even when the field is renamed; changing the name loses the value.

## Functions and values

- `[Function("has")]` on a method: `@if has(lantern) { }` or `$price = priceOf(map)`.
- `[Value("noteCount")]` on a property: read like a variable, also in text as `[noteCount]`. Scripts can't set it.

They return a text, a number, a `bool`, an enum, a character or a record. A function only answers a question; use a command to change something. Names can't be those of `Math` functions, like `min`.

## Content files

Keep content out of the code, so the author can edit it in the editor. `[Data]` reads a file of records, `[Config]` single settings.

```csharp
using System.Collections.Generic;
using System.Linq;
using Diorama;
using Microsoft.Xna.Framework.Input;

public sealed record Item(string Id, string Name, string Description, [FileIn("images/items")] string Picture = null);

[PluginId("inventory")]
public sealed class Inventory : Plugin
{
    [Data("items")] private IReadOnlyDictionary<string, Item> _items;
    [Config("limit")] private int _limit = 12;
    [Saved("bag")] private List<Item> _bag = new();

    [Value("itemCount")]
    public int ItemCount => _bag.Count;

    [Value("allItems")]
    public int AllItems => _items.Count;

    [Command("give")]
    public void Give(Item item)
    {
        if (_bag.Contains(item))
            return;

        if (_bag.Count >= _limit)
            throw new CommandException($"The bag is full, so '{item.Id}' doesn't fit.");

        _bag.Add(item);
        ShowNotice($"New item: {item.Name}");
    }

    [Command("take")]
    public void Take(Item item) => _bag.Remove(item);

    [Function("has")]
    public bool Has(Item item) => _bag.Contains(item);

    [QuickBarButton("Bag")]
    [OnKey(Keys.I)]
    public void OpenBag()
    {
        if (_bag.Count == 0)
            ShowNotice("The bag is empty");
        else
            ShowMenu("Bag", _bag, item => item.Name, item => ShowNotice(item.Description));
    }
}
```

`game/plugins/inventory/items.cdio`:

```cdio
lantern {
    name "Old lantern"
    description "Still has some oil in it."
}

map {
    name "Harbor map"
    description "The sandbank is marked in red."
}
```

In a script: `@give lantern`, `@if has(lantern) { }`, `You have [itemCount] of [allItems] things.`

- The record needs a text called `Id`, which is the block's name. The other parameters are the settings, starting with a small letter; ones with a default can be left out.
- The field is an `IReadOnlyDictionary<string, Item>` or an `IReadOnlyList<Item>`.
- A `[Data]` file has to exist, so create it together with the plugin. `game/plugins/<plugin id>/config.cdio` for `[Config]` is optional.
- One record type belongs to one `[Data]` file. Other plugins can take that record in their commands too.

## Menus

`ShowMenu(title, items, item => text, item => { ... })` shows a list in the novel's look.

- Opened by a script command, the script waits and something has to be picked. Opened by a button or a key, the player can close it with Escape or Back.
- `canClose: true` or `canClose: false` as the last argument decides it instead.
- An empty list is an error, so check for that first.

## Buttons, keys, events

| Attribute on a method | Runs |
|---|---|
| `[QuickBarButton("Bag")]` | button under the dialogue box |
| `[PauseMenuButton("Map")]` | button in the pause menu |
| `[TitleButton("Extras")]` | button on the title screen |
| `[OnKey(Keys.I)]` | key, while the story is on screen |
| `[On(GameEvent.SceneChanged)]` | when something happens |
| `[EveryFrame]` | every frame while the story is on screen; can take the seconds as a `float` |

- A button can have `ShowWhen = nameof(HasMap)`, the name of a `bool` property.
- Keys the engine uses can't be taken: A, Space, Escape, F5, F9, left and right Ctrl.
- Events: `NewGame`, `Loaded`, `LineShown`, `ChoicePicked`, `SceneChanged`, `LabelEntered`, `EndingReached`. The last four can receive a `string`: the choice's text, or the name of the scene, label or ending. `Only = "quay"` limits them to one.
- These methods return `void`.

```csharp
using Diorama;

public sealed class EventExamples : Plugin
{
    [Saved("steps")] private int _steps;

    public bool HasWalked => _steps > 0;

    [On(GameEvent.SceneChanged)]
    public void CountStep(string scene) => _steps++;

    [On(GameEvent.LabelEntered, Only = "harbor")]
    public void ArriveAtHarbor() => ShowNotice("The harbor");

    [PauseMenuButton("Steps", ShowWhen = nameof(HasWalked))]
    public void ShowSteps() => ShowNotice($"{_steps} places so far");
}
```

## Options for choices

```csharp
using System.Linq;
using Diorama;

[Needs("inventory")]
public sealed class ChoiceExamples : Plugin
{
    [ChoiceOption("needs")]
    public void NeedsItem(Choice choice, Item item)
    {
        if (!Get<Inventory>().Has(item))
            choice.Disable($"You need: {item.Name}");
    }

    [MenuOption("time")]
    public void LimitTime(ChoiceMenu menu, [Range(1, 60)] float seconds)
    {
        menu.PickAfter(seconds, menu.Choices.Last());
    }
}
```

In a script, options go before the choice's `@if`:

```dio
@menu #time 8 {
    "Light the way" #needs lantern {
        @jump cave
    }
    "Turn back" {
        @jump harbor
    }
}
```

`Choice` has `Text`, `Note` (a small line below), `Disable(reason)`, `Hide()` and `WasPicked`, which is true when the player picked it in any playthrough.

## Text tags

```csharp
using System;
using Diorama;
using Microsoft.Xna.Framework;

public sealed class TextEffects : Plugin
{
    [TextTag("shake")]
    public void Shake(Letter letter, float time, [Range(1, 10)] float strength = 2f)
    {
        letter.Offset = new Vector2(MathF.Sin(time * 40f + letter.Index * 2f) * strength, 0f);
    }

    [TextTag("item")]
    public string ShowItem(Item item) => $"{{color=#ffd666}}{item.Name}{{/color}}";
}
```

In a script: `taavi "{shake}No!{/shake} Not the {item=lantern}!"`

- A method that takes a `Letter` and the time changes how each letter is drawn, through `Offset`, `Color`, `Opacity` and `Scale`. It runs on every frame, so keep it light.
- A method that returns a text replaces the tag, and has no closing tag.
- Either can take one value after the `=`. In a C# `$"..."` text, a `{` is written `{{`.

## Screens

A screen takes over until it calls `Finish()`; a script command that opened it waits that long. Positions are pixels on a 1920x1080 screen, whatever the window's size.

```csharp
using System;
using Diorama;

public sealed class SafeLock : Plugin
{
    [Command("openSafe")]
    public void OpenSafe(Variable isOpen, [Range(0, 9)] int code)
    {
        isOpen.Set(false);
        ShowScreen(new SafeScreen(number => isOpen.Set(number == code)));
    }
}

public sealed class SafeScreen : PluginScreen
{
    private readonly Action<int> _choose;

    public override bool IsOverlay => true;

    public SafeScreen(Action<int> choose)
    {
        _choose = choose;
    }

    public override void Open()
    {
        AddShade();
        AddText("Which number?", 960, 240, size: 64f, isCentered: true);

        for (int number = 0; number < 10; number++)
        {
            int picked = number;
            AddButton(number.ToString(), 410 + number % 5 * 230, 420 + number / 5 * 130, () => Pick(picked), width: 180);
        }
    }

    private void Pick(int number)
    {
        _choose(number);
        Finish();
    }
}
```

In a script: `@openSafe safeIsOpen 7`, then `@if safeIsOpen { }`

| Method | Adds |
|---|---|
| `AddImage(image, x, y, width, height, click)` | a picture; size and click are optional |
| `AddHotspot(image, x, y, click)` | a picture that only shows under the mouse |
| `AddArea(x, y, width, height, click)` | an invisible rectangle to click |
| `AddText(text, x, y, size, color, width, isCentered)` | text, with text tags; `x` is the middle when centered |
| `AddButton(text, x, y, click, width)` | a button in the novel's look |
| `AddSlider(x, y, width, value, change)` | a slider from 0 to 1 |
| `AddShade(opacity)` | a dark layer over the story |

- Things are drawn in the order they are added, so the background comes first.
- An image name without a `/` is a background or illustration and fills the screen; otherwise it's a path from `game/`, like `"images/items/lantern"`.
- Each gives back a `ScreenItem` with `X`, `Y`, `Opacity` and `IsVisible`. `Remove(item)` and `Clear()` take things away; to show something new, `Clear()` and add everything again.
- `IsOverlay => true` keeps the story visible behind it. `ClosesOnEscape => true` lets Escape close it instead of opening the pause menu; use that for screens the player opens.
- For movement, override `Update(float deltaSeconds, PlayerInput input)` and call `base.Update(deltaSeconds, input)` in it. `input` has `MousePosition`, `IsClicked`, `IsMouseDown`, `IsPressed(key)` and `IsHeld(key)`.
- `Confirm(question, confirmText, action)` asks before doing something.

## Drawing on the game

For something that is always there, like points or a clock.

```csharp
using Diorama;
using Microsoft.Xna.Framework;

public sealed class Money : Plugin
{
    [Saved("amount")] private int _amount;

    [Value("money")]
    public int Amount => _amount;

    [Command("money")]
    public void Change(int amount) => _amount += amount;

    [Draw(Layer.AboveText)]
    public void Show(Canvas canvas)
    {
        canvas.DrawRectangle(40, 40, 320, 90, Color.Black, 0.6f);
        canvas.DrawText($"{_amount} coins", 64, 62);
    }
}
```

- Layers: `AboveScene` (below the text box), `AboveText` (below menus and screens), `AboveEverything` (also on the title screen).
- `DrawImage(image, x, y, width, height, opacity)`, `DrawRectangle(x, y, width, height, color, opacity)`, `DrawText(text, x, y, size, color, width, isCentered, opacity)`.
- Only draw in there. Change things that move in an `[EveryFrame]` method, which stops while a menu is open.

## Replacing built-in screens

`[Replaces(BuiltInScreen.Title)]` on a `PluginScreen` uses it instead of the engine's: `Title`, `PauseMenu`, `Save`, `Load`, `Settings`, `Gallery`, `TextLog`. It needs no plugin class. To use a plugin, take it in the constructor: `public MyPause(Inventory inventory)`.

```csharp
using Diorama;

[Replaces(BuiltInScreen.Title)]
public sealed class QuayTitle : PluginScreen
{
    public override void Open()
    {
        AddImage("quay", 0, 0);
        AddText(Engine.Config.Title, 160, 180, size: 96f);

        if (Engine.LatestSave is SaveSlot save)
            AddButton("Continue", 160, 510, () => Engine.LoadSave(save.Name), width: 420);

        AddButton("New game", 160, 620, Engine.StartNewGame, width: 420);
        AddButton("Load", 160, 730, Engine.OpenLoadScreen, width: 420);
        AddButton("Settings", 160, 840, Engine.OpenSettings, width: 420);
        AddButton("Quit", 160, 950, Engine.Exit, width: 420);
    }
}
```

Keep everything the built-in screen offers, including `Engine.GetTitleButtons()` or `Engine.GetPauseMenuButtons()` when other plugins add buttons. If only colors, fonts or images should change, `look.cdio` is enough.

## Using another plugin

`[Needs("inventory")]` with the other plugin's ID on the class, then `Get<Inventory>()` anywhere in it, as in `ChoiceExamples` above.

## The engine

`Engine` gives everything else. Often useful:

- `Engine.Variables.Get("trust")` (a `double`, `bool` or `string`) and `Engine.Variables.Set("trust", 3)`. For a variable a command sets, take a `Variable` parameter instead, so that scripts know about it. A plugin that sets others lists them: `public override IReadOnlyCollection<string> VariableNames => new[] { "trust" };`
- `Engine.Characters["taavi"]` with `Id`, `DisplayName`, `NameColor`.
- `Engine.CurrentScene.Characters`, each with `Name`, `Position` and `IsShown`.
- `Engine.Audio.PlayEffect("audio/sfx/doorChime.ogg")` with the whole path.
- `Engine.Config.Title`, `Engine.IsSkipping`, `Engine.OpenGallery()`, `Engine.Autosave()`.

For anything not listed here, see [DioramaEngine.cs](../Diorama/DioramaEngine.cs) and [Diorama/Plugins](../Diorama/Plugins).

## Rules that are easy to miss

- Players run your code. Don't write files, use the network or start programs unless the novel really needs it, and only use plugins from people you trust.
- Don't draw the text box, menus or saves yourself; the built-in ones already follow `look.cdio`.
- Errors in a plugin show a screen with the plugin's name and line. Don't catch exceptions just to hide them.
- `ShowNotice` is a short message at the top of the screen; story text belongs in the script.
