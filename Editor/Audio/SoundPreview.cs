using System;
using System.Diagnostics;
using Avalonia.Threading;
using Microsoft.Xna.Framework;

namespace Diorama.Editor;

public sealed class SoundPreview
{
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(0.05);

    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _elapsed = new();

    private AudioPlayer _player;
    private TimeSpan _duration;

    public event Action Changed;

    public NovelSound Sound { get; private set; }

    public SoundPreview()
    {
        _timer = new DispatcherTimer { Interval = UpdateInterval };
        _timer.Tick += (_, _) => Update();
    }

    public void Play(GameFiles files, string relativePath, NovelSound sound, TimeSpan duration)
    {
        Stop();

        FrameworkDispatcher.Update();
        _player = new AudioPlayer(files);

        try
        {
            if (sound.Kind == SoundKind.Effect)
                _player.PlayEffect(relativePath);
            else
                _player.PlayMusic(relativePath, 0f);
        }
        catch
        {
            _player.Dispose();
            _player = null;
            throw;
        }

        Sound = sound;
        _duration = duration;
        _elapsed.Restart();
        _timer.Start();
        Changed?.Invoke();
    }

    public void Stop()
    {
        if (_player is null)
            return;

        _timer.Stop();
        _player.Dispose();
        _player = null;
        Sound = null;
        Changed?.Invoke();
    }

    private void Update()
    {
        FrameworkDispatcher.Update();
        _player.Update((float)UpdateInterval.TotalSeconds);

        if (_elapsed.Elapsed > _duration)
            Stop();
    }
}
