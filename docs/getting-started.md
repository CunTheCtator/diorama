# Getting started

This makes a small novel with one character, a choice and an ending, and then releases it. You need the editor (see the [README](../README.md#get-the-editor)) and one picture of a place, 1920x1080 if you can.

## 1. Make the novel

Choose **New novel...** and pick an empty folder. The folder's name becomes the title. The editor creates:

```
My Novel/
  game/
    config.cdio         title, first label, title screen
    characters.cdio     the characters
    start.dio           the script
```

Everything you add later goes into `game/` too:

```
    look.cdio           colors, borders and fonts
    gallery.cdio        gallery titles and endings
    images/             backgrounds/, cgs/, characters/, interface/, masks/
    audio/              music/, sfx/, voice/
    plugins/            C# plugins
```

These are ordinary files, so you can also edit them in any text editor and keep them in Git.

## 2. Add a character

Open `characters.cdio` in the editor. It has two views, **Form** and **Text**. In the form, add a character with the name `mira` in scripts and "Mira" on screen. As text it looks like this:

```cdio
mira {
    name "Mira"
    color #d8a53a
}
```

A character who only speaks needs no pictures. For one who also appears, add an image with the expression name `default`.

## 3. Add a background

In the **Images** panel, add your picture as a background with the name `harbor`. It is saved as `game/images/backgrounds/harbor.png`.

## 4. Write the scene

Replace the contents of `start.dio`:

```dio
@label start {
    $waited = false
    @scene harbor #fade 1
    The ferry is already moving when I reach the quay.
    mira "You're late."

    @menu {
        "Blame the bus" {
            mira "There is no bus."
        }
        "Say nothing" {
            $waited = true
            mira "Well.{w=0.5} There's another one at nine."
        }
    }

    @if waited {
        We sit down on the wall and wait for it.
        @end nineOClock
    } @else {
        She walks off toward the town.
        @end
    }
}
```

- A line that starts with a character's name and has quotes is dialogue. Any other plain line is narration.
- Lines that start with `@` are commands, and lines that start with `$` set a variable.
- Every way through a label has to finish with `@jump` or `@end`.

Problems are underlined while you type.

## 5. Add the ending

`@end nineOClock` unlocks an ending, which needs a title. Create `gallery.cdio` with:

```cdio
endings {
    nineOClock "The nine o'clock boat"
}
```

## 6. Play it

Press **Play** to start from the title screen. **Ctrl+Enter** (**Cmd+Enter** on a Mac) starts at the label the cursor is in, which saves time in a long novel. The live preview shows the line you are on.

Keys in the game:

| Key | |
|---|---|
| Click, Space | next line |
| Ctrl, held | skip |
| A | auto mode |
| F5, F9 | quicksave, quickload |
| Escape | pause menu |

## 7. Release it

**Check everything** reads every line, setting, image, sound and plugin, and lists what is wrong. Then choose **Release...** and tick the systems you want. The packages appear in the novel's `release/` folder:

| System | Files |
|---|---|
| Windows | `.exe` that runs as it is, `.zip`, `.msi`, and `Setup.exe` if you ticked it (needs [NSIS](https://nsis.sourceforge.io)) |
| Mac, Apple Silicon | `.dmg`, `.pkg`, `.zip` |
| Linux | `.AppImage`, `.deb`, `.tar.gz` |

The same from a command line, with Diorama's source: `dotnet run -c Release --project ReleaseBuilder -- "My Novel" --windows`.

- Put `Third-party notices.txt`, from the same folder, wherever you share the novel.
- Tell players about the [warnings](../README.md#security-warnings-when-opening-a-program) their system shows, since the packages aren't signed.
- Players' saves are in their Documents folder, in a folder named after the title. If you change the title later, they lose sight of their saves.

## Next

- Open [the example](../examples/LostProperty) and change things in it
- [Scripts](scripts.md), [Settings](settings.md), [Plugins](plugins.md)
