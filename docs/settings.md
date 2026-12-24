# Settings files (.cdio)

## Rules for every .cdio file

```cdio
title "Night Ferry"
fade 1.5

taavi {
    name "Taavi Kull"
    color #7fa86a
}
```

- One setting per line: a name, a space, one value. No `=`, `:`, commas or semicolons.
- A block is `name {` at the end of a line, its settings, and `}` on a line of its own. Blocks can't be inside other blocks, and `name { }` on one line can't be read.
- A value with spaces goes in quotes. There is no way to write a `"` inside a value, so use typographic quotes or an apostrophe.
- Colors are `#` and six hex digits. Switches are `true` or `false`. Decimals use a point.
- Comments are only `// to the end of the line`; `/* */` doesn't work here.
- A setting or block that appears twice, or one the engine doesn't know, is an error.

## config.cdio

Required. Only `title` and `start` have to be there.

| Setting | Meaning | When left out |
|---|---|---|
| `title "Text"` | the name; saves are kept in a folder named after it | required |
| `start name` | the label a new game starts at | required |
| `version 1.2.0` | shown by the installer | 1.0.0 |
| `icon name` | `images/<name>.png`, square, at least 256x256 | the logo |
| `fade 1` | seconds for a transition without a time | 1 |
| `musicFade 5` | seconds two tracks crossfade | 5 |
| `textSpeed 45` | letters per second, until the player changes it | 45 |
| `font name.ttf`, `boldFont name.ttf` | a font file in `game/` | Arial |
| `fontSize 38` | | 38 |

```cdio
title "Night Ferry"
start start
version 1.0.0
fade 1
musicFade 5

titleScreen {
    background office
    logo logo
    music nightDesk
}

globals {
    finishedOnce false
    playthroughs 0
    lastName ""
}
```

- `titleScreen`: every line is optional. `logo` is `images/<name>.png` and replaces the title text.
- `globals`: variables kept between playthroughs, each with its starting value. A text needs quotes even when it has no spaces.

## characters.cdio

Required, even when empty. One block per character; the block's name is the ID scripts use.

```cdio
taavi {
    name "Taavi Kull"
    color #7fa86a
    scale 0.9
}

renske {
    name "Renske"
}
```

- `name` is required. `color` is the color of the name (white), `scale` the size of the pictures (1), and `outfit` the starting outfit of a character drawn in layers (`default`).
- A character who only speaks needs no images.
- `oldNames` is written by the editor when a character is renamed. Leave it as it is.
- Images: `images/characters/<id>/<expression>.png`, and include a `default.png`. In layers: `body.png`, `faces/<expression>.png`, `outfits/<name>.png` and `items/<name>.png`, all the same size.

## assets.cdio

Optional. Global aliases: a short name and a path from `game/`, with the extension.

```cdio
map "images/cgs/oldMap.png"
```

An alias also wins over a file with the same name.

## gallery.cdio

Optional. The gallery finds images by itself; this file adds titles, order, hidden images and endings.

```cdio
images {
    quay "The quay at night"
}

hidden {
    office true
}

endings {
    quayEnding "The first crossing"
}
```

- `images`: a title for each; the ones listed come first. `""` lists an image without a title.
- `hidden`: images the gallery leaves out.
- `endings`: every name used in `@end name`, with the title players see. An ending that isn't listed here is an error in the script.
- `enabled false` at the top, outside the blocks, turns the gallery off.

## look.cdio

Optional, and so is every line in it; what isn't set keeps the engine's own look. Write only what should change. Sizes are in pixels on a 1920x1080 screen, and opacities go from 0 to 1.

| Block | Settings |
|---|---|
| `dialogueBox` | panel settings, `textColor`, `shadow`, `left`, `right`, `bottom`, `lines`, `horizontalPadding`, `verticalPadding` |
| `namePlate` | panel settings, `textColor` (a color or `character`), `position` (`left`, `center`, `right`), `overlap` (0 to 1) |
| `buttons`, `hoveredButtons` | panel settings, `textColor`; used for choices, menus and the small buttons |
| `menus` | `color`, `bottomColor`, `image`, `textColor`, `accentColor`, `shadeColor`, `titleButtons` (`left`, `center`, `right`) |
| `novelPage` | `color`, `opacity`, `image`, `textColor`, `shadow`, `left`, `right`, `top`, `bottom` |

Panel settings: `color`, `bottomColor`, `opacity`, `bottomOpacity`, `border`, `borderOpacity`, `borderWidth`, `corner`, `image`, `slice`.

- `color` alone fills the whole panel; add `bottomColor` for a gradient.
- `image name` is `images/interface/<name>.png`, stretched to fit. `slice 40` keeps its outer 40 pixels undistorted.
- Without `color`, the name plate has the character's color.
- With a `color` or `image` in `buttons` and no `hoveredButtons`, the hovered look is made from it.

```cdio
dialogueBox {
    color #f3e9d8
    opacity 0.95
    border #6b4f35
    borderWidth 3
    corner 12
    textColor #3a2c20
    shadow false
}

buttons {
    color #6b4f35
    textColor #fff8ea
}
```

Keep text readable: a light box needs a dark `textColor` and `shadow false`.

## Plugin content files

A plugin reads its content from `game/plugins/<plugin id>/`. The plugin's code decides which files and settings exist.

- `[Data("items")]` reads `items.cdio`, one block per record. The block's name is the record's `Id`, and each other parameter of the record is a setting starting with a small letter. Parameters with a default can be left out. The file has to exist.
- `[Config("limit")]` reads `limit` from `config.cdio` in the plugin's folder, without blocks. This file is optional.
- An array is one text with spaces: `tags "old light"`. A record or character is written as its name.
- Plugin numbers can be negative.
