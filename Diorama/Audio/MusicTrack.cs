using System;
using Microsoft.Xna.Framework.Audio;

namespace Diorama;

public sealed class MusicTrack : IDisposable
{
    private const int BufferCount = 5;

    private static readonly TimeSpan BufferDuration = TimeSpan.FromSeconds(0.2);

    private readonly SoundFile _file;
    private readonly DynamicSoundEffectInstance _output;
    private readonly Tween _volume;

    private float _masterVolume;

    public string Path { get; }
    public float Volume => _volume.Value;
    public bool IsStopping => _volume.Target <= 0f;
    public bool IsSilent => IsStopping && !_volume.IsActive;

    public MusicTrack(GameFiles files, string path, float volume, float masterVolume)
    {
        Path = path;
        _file = SoundFile.Open(files, path);
        _volume = new Tween(volume);
        _masterVolume = masterVolume;

        try
        {
            _output = new DynamicSoundEffectInstance(_file.SampleRate, _file.Channels);
            FillBuffers();
            ApplyVolume();
            _output.Play();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void FadeTo(float volume, float seconds) => _volume.Start(volume, seconds);

    public void Update(float deltaSeconds, float masterVolume)
    {
        _masterVolume = masterVolume;
        _volume.Update(deltaSeconds);
        ApplyVolume();
        FillBuffers();

        if (_output.State == SoundState.Stopped)
            _output.Play();
    }

    public void Dispose()
    {
        _output?.Dispose();
        _file.Dispose();
    }

    private void FillBuffers()
    {
        while (_output.PendingBufferCount < BufferCount)
            _output.SubmitBuffer(_file.ReadLooping(BufferDuration));
    }

    private void ApplyVolume() => _output.Volume = MathF.Sin(_volume.Value * MathF.PI / 2f) * _masterVolume;
}
