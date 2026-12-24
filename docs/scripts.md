# Scripts (.dio)

## Structure

Everything is inside a label. Labels can be in any `.dio` file directly in `game/`, and their names are unique across all files. The game starts at the label named by `start` in `config.cdio`.

```dio
@label office {
    @scene office #fade 1
    @show taavi smile #at left
    taavi "You made it!"
    The last bus pulls away behind him.
    @jump harbor
}
```

- Every way through a label has to finish with `@jump` or `@end`. If the last thing is an `@if`, it needs an `@else`, and every branch and every choice has to finish that way too.
- One statement per line. Indentation is only for reading; use 4 spaces.
- Comments: `// to the end of the line` and `/* a block */`.

## Lines of text

| Line | Example |
|---|---|
| Dialogue: character ID, then the text in quotes | `taavi "Welcome aboard."` |
| Inner thought: `*` after the opening quote, nothing at the end | `renske "*He checked his watch again."` |
| With a voice file | `taavi "Welcome." #voice taavi_012` |
| Narration: any plain line, without quotes | `The engine is louder than I remember.` |

- In dialogue, write `\"` for a quote and `\\` for a backslash. In narration quotes are normal characters.
- A thought is shown in italics and the `*` isn't shown.
- A line is what the player reads before clicking, so split long speeches into several lines. The box holds 4 lines of text by default.
- Narration has to be on a line of its own, also inside `{ }`.

## Text tags

They work in dialogue, narration and choices.

| Tag | Effect |
|---|---|
| `{b}...{/b}` `{i}...{/i}` | bold, italic |
| `{color=#ff8800}...{/color}` | color, always six hex digits |
| `{size=1.5}...{/size}` | times the normal size, up to 5 |
| `{speed=0.5}...{/speed}` | typing speed, 0.5 is half |
| `{w=0.5}` | pause for half a second |
| `{w}` | wait for a click, then the line goes on |
| `{{` | a normal `{` |

Close the tag opened last first. Plugins can add more tags.

```dio
taavi "Well{w=0.5}... {b}fine{/b}.{w} Let's go."
```

## Variables

Types: number, `true`/`false`, and text in quotes. A variable exists from its first assignment.

```dio
$trust = 0
$trust += 1
$metBertil = true
$playerName = "Robin"
$score = round((trust * 2 + 1) / 3)
```

- `$` only stands in front of the name being set, with no space after it. Reading is by bare name: `$total = trust + 1`, `@if trust > 2`.
- Assignments: `=` `+=` `-=` `*=` `/=` `%=` `++` `--`.
- Math: `+ - * / %`, parentheses, and C#'s math functions starting with a small letter, like `min(a, b)`, `max`, `clamp(x, 0, 10)`, `round`, `floor`, `abs`, `sqrt`.
- `+` also joins two texts. A text and a number can't be joined or compared.
- In text, square brackets show a value: `taavi "Hi, [playerName]."` Only a name works in there, not math or a function.
- Reading a variable no script ever sets is an error when the game loads. Reading one before it was set on this playthrough is an error at that line, so set the starting values in the first label.
- Global variables keep their value between playthroughs. They are declared in `config.cdio` and then used like any other.

## Conditions

`== != < > <= >=`, `&& || !`, parentheses.

```dio
@if trust >= 3 && !lied {
    taavi "I believe you."
} @else if trust >= 1 {
    taavi "Maybe."
} @else {
    taavi "No."
}
```

## Choices

```dio
@menu {
    "Go to the lighthouse" {
        @jump quay
    }
    "Ask about the lighthouse" @if metBertil {
        $askedLight = true
        bertil "You really want to know?"
    }
}
```

- The `{` is on the same line as the choice.
- A choice with a false `@if` isn't shown. Leave at least one choice without a condition, since a menu with nothing to show stops the game with an error.
- After a choice's block the script goes on below the menu.
- A block with a single command can be one line, `"Go" { @jump quay }`, but one with narration can't.
- Ask the question in the line before the menu.

## Flow

- `@jump name`: go to the start of a label. It never returns.
- `@end`: finish and return to the title screen. `@end trueEnding` also unlocks that ending, which has to be listed under `endings` in `gallery.cdio`.

There is no call-and-return, and no loops except jumping to a label. For a part several routes share, set a variable before the `@jump` and branch on it at the end of the shared part.

## Pictures and characters

**`@scene name`** shows `images/backgrounds/<name>.png`, or else `images/cgs/<name>.png`, and **removes every character from the screen**, so `@show` them again afterwards. At most one transition:

```dio
@scene quay
@scene quay #fade 1.5
@scene quay #wipe left 1
@scene quay #mask circle 1
```

`#wipe` takes `left`, `right`, `top` or `bottom`. `#mask` takes `circle`, `blinds` or an image in `images/masks/`. The seconds can be left out; then `fade` from `config.cdio` counts.

**`@show character [expression]`** with `#at`, `#fade`, `#outfit`, `#holding`:

```dio
@show taavi smile #at left #fade 0.5
@show taavi sad
@show taavi #at right
```

- Positions: `left`, `midleft`, `center`, `midright`, `right`, or a number from 0 (left edge) to 100 (right edge).
- When the character is already there, whatever isn't mentioned stays as it was. The first time, without `#at`, it's the center, and without an expression it's `default`.
- The expression is `images/characters/<id>/<expression>.png`.
- A character drawn in layers has `body.png` and the folders `faces/`, `outfits/` and `items/` instead. Then `@show taavi smile #outfit uniform #holding clipboard` works. Outfit and item stay until changed, also in later scenes; `#holding nothing` puts the item away.

**`@hide character [#fade s]`** removes one.

## Movement and camera

The script doesn't wait for any of these; the next line shows at once.

```dio
@move taavi #at center #scale 0.8 #over 1.5 #ease smooth
@bob taavi #height 1.5 #every 2
@bob taavi #times 1 #height 4 #every 0.4
@bob taavi stop
@camera #at taavi #zoom 2 #over 2
@camera #at 80 #y 30
@camera reset #over 1
@shake #strength 2 #over 0.5
```

- `@move`: `#at`, `#y` (percent of the screen height, up is positive), `#scale` (1 is normal), `#over` (1 second when left out), `#ease` (`smooth`, `linear`, `in`, `out`). The character has to be on screen.
- `@bob` goes on until `stop`; with `#times 1` it is a single hop.
- `@camera`: `#at` a character's face, a position or 0 to 100 across the background, `#y` 0 (top) to 100 (bottom), `#zoom` 1 to 10. A new `@scene` starts with the normal view.

## Novel mode

`@nvl` switches to a full page where lines are stacked, `@clear` starts a new page, `@adv` goes back to the dialogue box. In the dialogue box, `@clear` hides the box until the next line.

## Audio

```dio
@play music nightDesk
@play sfx doorChime
@stop music
```

- Files are `.ogg`, `.mp3` or `.wav` in `audio/music/` and `audio/sfx/`; write the name without the extension.
- Music loops and crossfades from the track before it. It keeps playing across scenes and labels until something changes it.
- Only one sound effect plays at a time.

## Names and aliases

Names are bare words without the extension. A folder below the usual one works too: `@scene boat/deck`. Put a name with spaces in quotes.

`@alias` gives a short name to a file inside the current label. The path starts from `game/` and has the extension:

```dio
@alias map "images/cgs/oldMap.png"
@scene map
```

For the whole novel, put it in `assets.cdio` instead.

## Common mistakes

| Wrong | Right | Why |
|---|---|---|
| `taavi: "Hi"` | `taavi "Hi"` | the colon becomes part of the ID |
| `taavi smile "Hi"` | `@show taavi smile`, then `taavi "Hi"` | anything between the ID and the quote makes it narration, **without an error** |
| `Silence. "Who's there?"` | `Silence. Then: "Who's there?"` | one word followed by quoted text at the end of a line is read as dialogue |
| `$ trust = 1` | `$trust = 1` | no space after `$` |
| `@if $trust > 1` | `@if trust > 1` | `$` is only for setting |
| `@if trust = 1` | `@if trust == 1` | |
| `"Go" { We leave. }` | the narration on its own line | narration takes the whole line, with the `}` |
| `#fade=1` | `#fade 1` | |
| `See http://example.com` in narration | in quotes, or as dialogue | `//` starts a comment |
| a label ending with a line of text | add `@jump` or `@end` | a label never runs on into the next one |
| `@show` before `@scene` | `@scene` first | `@scene` clears the characters |

## Full example

```dio
@label start {
    $trust = 0
    @play music nightDesk
    @scene office #fade 1
    The door bangs behind me.
    @show taavi default #at center #fade 0.5
    taavi "You must be the new mate.{w=0.4} I'm Taavi."
    renske "*He already looks tired of me."

    @menu {
        "Thank him for waiting" {
            $trust += 1
            @show taavi smile
            taavi "Oh.{w} Sure."
        }
        "Ask about the boat" {
            taavi "You'll see it soon enough."
        }
    }

    @jump harbor
}

@label harbor {
    @scene quay #wipe left 1
    @show taavi default #at midleft

    @if trust > 0 {
        taavi "Come on, I'll show you the wheelhouse first."
        @end quayEnding
    } @else {
        taavi "Your bunk is below."
        @end
    }
}
```
