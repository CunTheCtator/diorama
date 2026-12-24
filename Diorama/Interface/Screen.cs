using System;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

public abstract class Screen : IDisposable
{
    public bool IsFinished { get; private set; }

    internal PluginCall Owner { get; set; }

    public virtual bool IsOverlay => false;
    public virtual bool CanPause => true;

    public abstract void Update(float deltaSeconds, PlayerInput input);

    public abstract void Draw(SpriteBatch spriteBatch);

    public void Finish() => IsFinished = true;

    public virtual void Dispose()
    {
    }
}
