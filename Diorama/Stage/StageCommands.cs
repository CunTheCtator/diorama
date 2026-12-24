using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Diorama;

public sealed class StageCommands
{
    private const string MaskExample = "'#mask' needs a mask and can have a time, like '#mask circle 1.5'.";
    private const float DefaultMoveSeconds = 1f;
    private const float DefaultBobHeight = 1.5f;
    private const float DefaultBobSeconds = 2f;
    private const float DefaultShakeStrength = 1.5f;
    private const float DefaultShakeSeconds = 0.5f;

    private readonly DioramaEngine _engine;
    private readonly INovelContent _novel;

    public StageCommands(DioramaEngine engine, INovelContent novel)
    {
        _engine = engine;
        _novel = novel;
    }

    public void Register(CommandRegistry commands)
    {
        commands.Register("scene", ChangeScene, CheckScene);
        commands.Register("show", Show, CheckShow);
        commands.Register("hide", Hide, CheckHide);
        commands.Register("move", Move, CheckMove);
        commands.Register("bob", MakeBob, CheckBob);
        commands.Register("camera", MoveCamera, CheckCamera);
        commands.Register("shake", Shake, CheckShake);
    }

    private void ChangeScene(CommandStatement command)
    {
        string path = GetBackgroundPath(command);
        var background = new Sprite(_engine.Textures.Get(path));

        (float seconds, TransitionMask mask) = GetTransition(command);
        _engine.ChangeScene(new Scene(background), seconds, mask);
        _engine.UnlockImage(path);
    }

    private void CheckScene(CommandStatement command)
    {
        _novel.CheckImage(GetBackgroundPath(command));

        if (GetMaskPath(command) is string maskPath)
            _novel.CheckImage(maskPath);
        else
            GetTransition(command);
    }

    private string GetBackgroundPath(CommandStatement command)
    {
        CommandReader.CheckUsage(command, 1, 1, "@scene background #fade 1.5", "fade", "wipe", "mask");

        if (command.Keywords.Count > 1)
            throw new CommandException("'@scene' can only use one of '#fade', '#wipe' and '#mask'.");

        return BackgroundImages.Find(_novel.Files, _novel.Aliases, command.Arguments[0]);
    }

    private (float Seconds, TransitionMask Mask) GetTransition(CommandStatement command)
    {
        if (command.Keywords.TryGetValue("wipe", out IReadOnlyList<string> wipe))
        {
            const string example = "'#wipe' needs a side and can have a time, like '#wipe left 1.5'. Sides: left, right, top, bottom.";
            return (GetSecondsAfterName(wipe, example), TransitionMask.FindWipe(wipe[0]) ?? throw new CommandException(example));
        }

        if (command.Keywords.TryGetValue("mask", out IReadOnlyList<string> mask))
        {
            float seconds = GetSecondsAfterName(mask, MaskExample);
            return (seconds, GetMaskPath(command) is string path
                ? _engine.CreateMask(_engine.Textures.Get(path))
                : TransitionMask.FindBuiltIn(mask[0]));
        }

        return (GetFadeSeconds(command), null);
    }

    private string GetMaskPath(CommandStatement command)
    {
        if (!command.Keywords.TryGetValue("mask", out IReadOnlyList<string> values))
            return null;

        GetSecondsAfterName(values, MaskExample);
        string path = _novel.Aliases.Resolve(values[0], $"images/masks/{values[0]}.png");

        return TransitionMask.FindBuiltIn(values[0]) is null || _novel.Files.Exists(path) ? path : null;
    }

    private float GetSecondsAfterName(IReadOnlyList<string> values, string example)
    {
        if (values.Count == 1)
            return _novel.Config.FadeSeconds;

        return values.Count == 2 && CommandReader.ParseNumber(values[1]) is >= 0f and var seconds
            ? seconds
            : throw new CommandException(example);
    }

    private void Show(CommandStatement command)
    {
        CharacterProfile profile = GetShownCharacter(command);
        string name = profile.Id;
        string expressionName = command.Arguments.ElementAtOrDefault(1);
        float? x = GetX(command);
        float fadeSeconds = GetFadeSeconds(command);
        CharacterSprite character = FindOnScreen(name);

        if (CommandReader.GetText(command, "outfit") is string outfit)
        {
            _novel.CharacterImages.CheckOutfit(profile, outfit);
            _engine.Outfits.Set(name, outfit);
            expressionName ??= character?.Expression.Name;
        }

        if (CommandReader.GetText(command, "holding") is string item)
        {
            HoldItem(profile, item);
            expressionName ??= character?.Expression.Name;
        }

        if (character is null)
        {
            character = new CharacterSprite(
                name,
                x ?? StagePositions.GetX(StagePosition.Center),
                profile.Scale,
                _engine.LoadExpression(profile, expressionName ?? CharacterImages.DefaultExpression)
            );
            character.Hide();
            _engine.CurrentScene.Add(character);
        }
        else
        {
            if (x is float newX)
                character.Move(newX, character.Y, character.Size);

            if (expressionName is not null)
                character.SetExpression(_engine.LoadExpression(profile, expressionName));
        }

        character.Show(fadeSeconds);
    }

    private void HoldItem(CharacterProfile profile, string item)
    {
        if (item == CharacterImages.NoItem)
        {
            _engine.HeldItems.Remove(profile.Id);
            return;
        }

        _novel.CharacterImages.CheckItem(profile, item);
        _engine.HeldItems.Set(profile.Id, item);
    }

    private void CheckShow(CommandStatement command)
    {
        CharacterProfile profile = GetShownCharacter(command);
        GetX(command);
        GetFadeSeconds(command);
        string outfit = CommandReader.GetText(command, "outfit");
        string item = CommandReader.GetText(command, "holding");

        if (item == CharacterImages.NoItem)
            item = null;

        if (outfit is not null)
            _novel.CharacterImages.CheckOutfit(profile, outfit);

        if (item is not null)
            _novel.CharacterImages.CheckItem(profile, item);

        if (outfit is not null || item is not null)
            _novel.CharacterImages.CheckLayers(profile, outfit, item);

        if (command.Arguments.Count == 2)
            _novel.CharacterImages.CheckExpression(profile, command.Arguments[1], outfit, item);
    }

    private CharacterProfile GetShownCharacter(CommandStatement command)
    {
        CommandReader.CheckUsage(command, 1, 2, "@show character expression #at left #fade 1.5", "at", "fade", "outfit", "holding");
        return GetCharacter(command.Arguments[0]);
    }

    private CharacterProfile GetCharacter(string name)
    {
        return _novel.Characters.TryGetValue(name, out CharacterProfile profile)
            ? profile
            : throw new CommandException($"Unknown character '{name}'.");
    }

    private void CheckHide(CommandStatement command)
    {
        CommandReader.CheckUsage(command, 1, 1, "@hide character #fade 1.5", "fade");
        GetCharacter(command.Arguments[0]);
        GetFadeSeconds(command);
    }

    private void Hide(CommandStatement command)
    {
        CommandReader.CheckUsage(command, 1, 1, "@hide character #fade 1.5", "fade");

        FindOnScreen(command.Arguments[0])?.Hide(GetFadeSeconds(command));
    }

    private CharacterSprite FindOnScreen(string name)
    {
        return _engine.CurrentScene.Characters.FirstOrDefault(character =>
            character.Name == name && (character.IsShown || character.IsFading));
    }

    private void Move(CommandStatement command)
    {
        CheckMove(command);
        CharacterSprite character = GetOnScreen(command);

        character.Move(
            GetX(command) ?? character.X,
            CommandReader.GetNumber(command, "y", -100f, 100f) / 100f ?? character.Y,
            CommandReader.GetNumber(command, "scale", 0.01f, 20f) ?? character.Size,
            GetSeconds(command, DefaultMoveSeconds),
            CommandReader.GetEasing(command)
        );
    }

    private void CheckMove(CommandStatement command)
    {
        CommandReader.CheckUsage(command, 1, 1, "@move character #at center #over 1", "at", "y", "scale", "over", "ease");
        GetCharacter(command.Arguments[0]);
        GetX(command);
        CommandReader.GetNumber(command, "y", -100f, 100f);
        CommandReader.GetNumber(command, "scale", 0.01f, 20f);
        CommandReader.GetEasing(command);
        GetSeconds(command, DefaultMoveSeconds);
    }

    private void MakeBob(CommandStatement command)
    {
        CheckBob(command);
        CharacterSprite character = GetOnScreen(command);

        character.Bob = command.Arguments.Count == 2 ? null : new Bob(
            (CommandReader.GetNumber(command, "height", 0f, 100f) ?? DefaultBobHeight) / 100f,
            CommandReader.GetNumber(command, "every", 0.05f, 600f) ?? DefaultBobSeconds,
            (int?)CommandReader.GetNumber(command, "times", 1f, 1000f)
        );
    }

    private void CheckBob(CommandStatement command)
    {
        const string example = "@bob character #height 1.5 #every 2' or '@bob character stop";

        CommandReader.CheckUsage(command, 1, 2, example, "height", "every", "times");
        GetCharacter(command.Arguments[0]);

        if (command.Arguments.Count == 2 && (command.Arguments[1] != "stop" || command.Keywords.Count > 0))
            throw new CommandException($"'@bob' should look like '{example}'.");

        CommandReader.GetNumber(command, "height", 0f, 100f);
        CommandReader.GetNumber(command, "every", 0.05f, 600f);
        CommandReader.GetNumber(command, "times", 1f, 1000f);
    }

    private void MoveCamera(CommandStatement command)
    {
        CheckCamera(command);
        Camera camera = _engine.CurrentScene.Camera;
        float seconds = GetSeconds(command, DefaultMoveSeconds);
        Easing easing = CommandReader.GetEasing(command);

        if (command.Arguments.Count == 1)
        {
            camera.Reset(seconds, easing);
            return;
        }

        (float x, float y) = GetFocus(command, camera);
        float zoom = CommandReader.GetNumber(command, "zoom", 1f, Camera.MaxZoom) ?? camera.Zoom;
        camera.MoveTo(x, CommandReader.GetNumber(command, "y", 0f, 100f) / 100f ?? y, zoom, seconds, easing);
    }

    private (float X, float Y) GetFocus(CommandStatement command, Camera camera)
    {
        if (CommandReader.GetText(command, "at") is not string target)
            return (camera.X, camera.Y);

        if (CommandReader.ParseNumber(target) is float percent)
            return (percent / 100f, camera.Y);

        Point stageSize = DioramaEngine.StageSize;
        Rectangle world = _engine.CurrentScene.GetWorld(stageSize);

        if (StagePositions.Parse(target) is StagePosition position)
            return ((stageSize.X * StagePositions.GetX(position) - world.X) / world.Width, camera.Y);

        CharacterSprite character = FindOnScreen(target)
            ?? throw new CommandException($"'{target}' isn't on screen, so the camera can't look at them.");
        Vector2 face = character.GetFacePosition(stageSize);

        return ((face.X - world.X) / world.Width, (face.Y - world.Y) / world.Height);
    }

    private void CheckCamera(CommandStatement command)
    {
        const string example = "@camera #at taavi #zoom 1.5 #over 2' or '@camera reset #over 1";

        CommandReader.CheckUsage(command, 0, 1, example, "at", "y", "zoom", "over", "ease");
        bool isReset = command.Arguments.Count == 1;
        bool hasTarget = command.Keywords.Keys.Any(keyword => keyword is "at" or "y" or "zoom");

        if (isReset == hasTarget || isReset && command.Arguments[0] != "reset")
            throw new CommandException($"'@camera' should look like '{example}'.");

        if (CommandReader.GetText(command, "at") is string target && StagePositions.Parse(target) is null)
        {
            if (CommandReader.ParseNumber(target) is null)
                GetCharacter(target);
            else
                CommandReader.GetNumber(command, "at", 0f, 100f);
        }

        CommandReader.GetNumber(command, "y", 0f, 100f);
        CommandReader.GetNumber(command, "zoom", 1f, Camera.MaxZoom);
        CommandReader.GetEasing(command);
        GetSeconds(command, DefaultMoveSeconds);
    }

    private void Shake(CommandStatement command)
    {
        CheckShake(command);
        float strength = CommandReader.GetNumber(command, "strength", 0.1f, 20f) ?? DefaultShakeStrength;

        _engine.CurrentScene.Camera.Shake(strength / 100f, GetSeconds(command, DefaultShakeSeconds));
    }

    private void CheckShake(CommandStatement command)
    {
        CommandReader.CheckUsage(command, 0, 0, "@shake #strength 1.5 #over 0.5", "strength", "over");
        CommandReader.GetNumber(command, "strength", 0.1f, 20f);
        GetSeconds(command, DefaultShakeSeconds);
    }

    private CharacterSprite GetOnScreen(CommandStatement command)
    {
        string name = command.Arguments[0];
        return FindOnScreen(name) ?? throw new CommandException($"'{name}' isn't on screen. Use '@show {name}' first.");
    }

    private static float GetSeconds(CommandStatement command, float defaultSeconds)
    {
        return CommandReader.GetNumber(command, "over", 0f, 600f) ?? defaultSeconds;
    }

    private static float? GetX(CommandStatement command)
    {
        if (!command.Keywords.TryGetValue("at", out IReadOnlyList<string> values))
            return null;

        string value = values.Count == 1 ? values[0] : "";

        if (StagePositions.Parse(value) is StagePosition position)
            return StagePositions.GetX(position);

        return CommandReader.ParseNumber(value) is >= -100f and <= 200f and var percent
            ? percent / 100f
            : throw new CommandException(
                "'#at' needs one of: left, midleft, center, midright, right, or a number, where 0 is the left edge and 100 the right one.");
    }

    private float GetFadeSeconds(CommandStatement command)
    {
        if (!command.Keywords.TryGetValue("fade", out IReadOnlyList<string> values))
            return 0f;

        if (values.Count == 0)
            return _novel.Config.FadeSeconds;

        if (values.Count == 1 &&
            float.TryParse(values[0], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float seconds))
        {
            return seconds;
        }

        throw new CommandException("'#fade' needs a number of seconds, like '#fade 1.5', or nothing after it.");
    }
}
