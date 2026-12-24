# Diorama

A visual novel engine with a desktop editor. You write scenes in a small script language, add pictures and sound, and release the finished novel for Windows, Mac and Linux from the same window. No programming needed; when you want something the scripts can't do, you can write a plugin in C#.

![A scene from the example novel](docs/images/choices.png)

```dio
@label start {
    @play music nightDesk
    @scene office #fade 1.5
    @show taavi worried #at left
    renske "Evening. Lost something?"
    taavi "An umbrella."

    @menu {
        "What color was it?" {
            taavi "Black.{w=0.5} Dark green."
        }
        "Tell him the desk is closed" {
            @jump closingTime
        }
    }

    @jump shelf
}
```

## What it does

- Dialogue, choices, variables, conditions and multiple endings
- Characters as whole pictures or in layers, with movement, camera and scene transitions
- Saves, autosaves, skip, auto mode, text log, gallery and settings, all built in
- Its own look for every novel: colors, borders, fonts and images
- An editor with a live preview, checking while you type, and forms for characters, look and gallery
- Plugins for new commands, screens, items, minigames and text effects
- Releases for Windows (`.exe`, `.zip`, `.msi`, `Setup.exe`), Mac (`.dmg`, `.pkg`, `.zip`; Apple Silicon only) and Linux (`.AppImage`, `.deb`, `.tar.gz`), built from any of the three

## Get the editor

There are no ready-made downloads yet, so build it from source:

1. Install the [.NET SDK](https://dotnet.microsoft.com/download), version 9 or newer.
2. Download or clone this repository.
3. In its folder, run:

```
dotnet run -c Release --project Editor
```

To make installable packages of the editor, run `dotnet run -c Release --project ReleaseBuilder -- --editor` with `--windows`, `--mac` or `--linux`. They end up in `release/`. The Windows `Setup.exe` is optional: add `--installer`, with [NSIS](https://nsis.sourceforge.io) installed.

## Start here

- [Getting started](docs/getting-started.md): your first novel, from an empty folder to a release
- [Scripts](docs/scripts.md): everything a `.dio` file can do
- [Settings](docs/settings.md): characters, title screen, look, gallery and endings
- [Plugins](docs/plugins.md): new commands and screens in C#

## The example

[examples/LostProperty](examples/LostProperty) is a complete short novel with four endings, drawn in simple programmer art. Open that folder in the editor, or run it straight from the source:

```
dotnet run -c Release --project Editor -- examples/LostProperty
```

Its plugin, [LostProperty.cs](examples/LostProperty/game/plugins/LostProperty.cs), adds the shelf you search by clicking, the item tags and the **Tags** button. The items themselves are in [items.cdio](examples/LostProperty/game/plugins/lostProperty/items.cdio), so you can change them without touching the code.

![The shelf screen, made by the example plugin](docs/images/plugin-screen.png)

## Security warnings when opening a program

The editor, and the novels you release with it, are not signed with a paid certificate, so Windows and Mac warn about them the first time after a download. Only continue if you trust where the file came from.

- **Windows:** in "Windows protected your PC", click **More info**, then **Run anyway**.
- **Mac:** try to open it once, then go to **System Settings > Privacy & Security** and click **Open Anyway**.
- **Linux:** an `.AppImage` has to be allowed to run first: `chmod +x "My Novel Linux.AppImage"`.

If you publish a novel, tell your players the same.

## What is in this repository

| Folder | |
|---|---|
| `Diorama/` | the engine |
| `Player/` | the program that runs a released novel |
| `Editor/` | the editor, made with Avalonia |
| `ReleaseBuilder/` | the full check and the packages for each system |
| `examples/` | the example novel |
| `docs/` | the guide |

`dotnet build Diorama.sln -c Release` builds all of it. The engine uses [MonoGame](https://monogame.net).

## License

Diorama and the example novel are under the [MIT License](LICENSE). You can sell what you make with it, and your novel stays yours.

Diorama contains other people's work under their own licenses, listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt). Every release you build comes with a copy, `Third-party notices.txt`. Include it wherever you share your novel.
