using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework.Audio;

namespace Diorama;

public sealed class AudioPlayer : IDisposable
{
    private readonly GameFiles _files;
    private readonly List<MusicTrack> _tracks = new();
    private readonly Dictionary<string, SoundEffect> _effects = new();

    private SoundEffectInstance _currentEffect;
    private SoundEffect _voice;
    private SoundEffectInstance _playingVoice;
    private bool _hasAudioDevice = true;

    public float MusicVolume { get; set; } = 1f;
    public float EffectVolume { get; set; } = 1f;
    public float VoiceVolume { get; set; } = 1f;
    public bool IsVoicePlaying => _playingVoice is { State: SoundState.Playing };
    public string CurrentMusic => _tracks.Find(track => !track.IsStopping)?.Path;

    static AudioPlayer()
    {
        NativeLibraries.Load();
    }

    public AudioPlayer(GameFiles files)
    {
        _files = files;
    }

    public void PlayMusic(string path, float crossfadeSeconds)
    {
        if (CurrentMusic == path)
            return;

        WithAudioDevice(() =>
        {
            MusicTrack track = _tracks.Find(existing => existing.Path == path);

            if (track is null)
            {
                bool isCrossfade = _tracks.Count > 0 && crossfadeSeconds > 0f;
                track = new MusicTrack(_files, path, isCrossfade ? 0f : 1f, GetLoudness(MusicVolume));
                _tracks.Add(track);
            }

            foreach (MusicTrack other in _tracks.Where(other => other != track))
                FadeOut(other, crossfadeSeconds);

            track.FadeTo(1f, crossfadeSeconds);
        });
    }

    public void Check(string path)
    {
        using SoundFile file = SoundFile.Open(_files, path);
    }

    public void StopMusic(float fadeSeconds)
    {
        foreach (MusicTrack track in _tracks)
            FadeOut(track, fadeSeconds);
    }

    public void PlayEffect(string path)
    {
        WithAudioDevice(() =>
        {
            SoundEffect effect = GetEffect(path);

            _currentEffect?.Dispose();
            _currentEffect = effect.CreateInstance();
            _currentEffect.Volume = GetLoudness(EffectVolume);
            _currentEffect.Play();
        });
    }

    public void Forget(string changedFile)
    {
        foreach (string path in _effects.Keys.Where(path => GameFiles.Normalize(path) == GameFiles.Normalize(changedFile)).ToArray())
        {
            StopEffect();
            _effects[path].Dispose();
            _effects.Remove(path);
        }
    }

    public void StopEffect()
    {
        _currentEffect?.Dispose();
        _currentEffect = null;
    }

    public void PlayVoice(string path)
    {
        StopVoice();

        WithAudioDevice(() =>
        {
            _voice = Load(path);
            _playingVoice = _voice.CreateInstance();
            _playingVoice.Volume = GetLoudness(VoiceVolume);
            _playingVoice.Play();
        });
    }

    public void StopVoice()
    {
        _playingVoice?.Dispose();
        _voice?.Dispose();
        _playingVoice = null;
        _voice = null;
    }

    public void Update(float deltaSeconds)
    {
        if (_playingVoice is not null)
            _playingVoice.Volume = GetLoudness(VoiceVolume);

        foreach (MusicTrack track in _tracks)
            track.Update(deltaSeconds, GetLoudness(MusicVolume));

        foreach (MusicTrack track in _tracks.Where(track => track.IsSilent))
            track.Dispose();

        _tracks.RemoveAll(track => track.IsSilent);
    }

    public void Dispose()
    {
        foreach (MusicTrack track in _tracks)
            track.Dispose();

        StopEffect();
        StopVoice();

        foreach (SoundEffect effect in _effects.Values)
            effect.Dispose();
    }

    private static float GetLoudness(float volume)
    {
        float limited = Math.Clamp(volume, 0f, 1f);
        return limited * limited;
    }

    private static void FadeOut(MusicTrack track, float seconds)
    {
        if (!track.IsStopping)
            track.FadeTo(0f, seconds);
    }

    private SoundEffect GetEffect(string path)
    {
        if (!_effects.TryGetValue(path, out SoundEffect effect))
        {
            effect = Load(path);
            _effects.Add(path, effect);
        }

        return effect;
    }

    private SoundEffect Load(string path)
    {
        using SoundFile file = SoundFile.Open(_files, path);
        return new SoundEffect(file.ReadAll(), file.SampleRate, file.Channels);
    }

    private void WithAudioDevice(Action action)
    {
        if (!_hasAudioDevice)
            return;

        try
        {
            action();
        }
        catch (NoAudioHardwareException)
        {
            _hasAudioDevice = false;
        }
    }
}
