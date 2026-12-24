using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Diorama;

public sealed class ConfirmScreen : Screen
{
    private const int MaxTextWidth = 1200;
    private const int QuestionBottom = 420;

    private readonly TextLayout _question;
    private readonly ActionMenu _menu;
    private readonly Texture2D _shade;
    private readonly Color _textColor;

    public override bool IsOverlay => true;
    public override bool CanPause => false;

    public ConfirmScreen(DioramaEngine engine, string question, string confirmText, Action confirm)
    {
        _question = new TextLayout(engine.Fonts, engine.Config.FontSize, StyledText.Plain(question), MaxTextWidth);
        _textColor = engine.Look.Menus.ShadeTextColor;
        _shade = ShapeTextures.Gradient(engine.GraphicsDevice, 1, engine.Look.Menus.ShadeColor * 0.8f, engine.Look.Menus.ShadeColor * 0.8f);

        Point stage = DioramaEngine.StageSize;
        _menu = new ActionMenu(
            engine,
            new Rectangle(0, QuestionBottom, stage.X, 300),
            (confirmText, () =>
            {
                Finish();
                confirm();
            }),
            ("Cancel", Finish)
        );
    }

    public override void Update(float deltaSeconds, PlayerInput input)
    {
        if (input.IsPressed(Keys.Escape))
            Finish();
        else
            _menu.Update(input);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        Point stage = DioramaEngine.StageSize;
        var position = new Vector2(stage.X / 2f, QuestionBottom - _question.Size.Y);

        spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        spriteBatch.Draw(_shade, new Rectangle(Point.Zero, stage), Color.White);
        spriteBatch.End();

        _question.Draw(spriteBatch, position, _textColor, isCentered: true);
        _menu.Draw(spriteBatch);
    }

    public override void Dispose()
    {
        _menu.Dispose();
        _shade.Dispose();
    }
}
