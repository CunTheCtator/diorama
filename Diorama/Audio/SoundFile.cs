using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Audio;

namespace Diorama;

public sealed class SoundFile : IDisposable
{
    public const int MinSampleRate = 8000;
    public const int MaxSampleRate = 48000;

    public static readonly IReadOnlyList<string> Extensions = new[] { ".ogg", ".mp3", ".wav" };

    private readonly SoundDecoder _decoder;
    private readonly string _name;

    private float[] _samples = Array.Empty<float>();

    public int SampleRate => _decoder.SampleRate;
    public string Extension => _decoder switch
    {
        VorbisDecoder => ".ogg",
        WavDecoder => ".wav",
        _ => ".mp3"
    };
    public TimeSpan Duration => TimeSpan.FromSeconds((double)_decoder.Length / SampleRate);
    public AudioChannels Channels => (AudioChannels)_decoder.Channels;

    private SoundFile(SoundDecoder decoder, string name)
    {
        _decoder = decoder;
        _name = name;
    }

    public static string DescribeMissing(string path) => $"The sound '{path}' doesn't exist.";

    public static SoundFile Open(GameFiles files, string relativePath)
    {
        byte[] content = files.Read(relativePath)
            ?? throw new GameFileException(DescribeMissing(relativePath));

        return Read(content, relativePath);
    }

    public static SoundFile Read(byte[] content, string name)
    {
        SoundDecoder decoder;

        try
        {
            decoder = CreateDecoder(content);
        }
        catch (Exception)
        {
            throw Unreadable(name);
        }

        if (FindProblem(decoder, name) is not GameFileException problem)
            return new SoundFile(decoder, name);

        decoder.Dispose();
        throw problem;
    }

    public byte[] ReadAll() => Read((int)_decoder.Length, false);

    public byte[] ReadLooping(TimeSpan duration) => Read((int)(duration.TotalSeconds * SampleRate), true);

    public void Dispose() => _decoder.Dispose();

    private byte[] Read(int frameCount, bool isLooping)
    {
        int sampleCount = frameCount * _decoder.Channels;

        if (_samples.Length < sampleCount)
            _samples = new float[sampleCount];

        int filled = 0;
        bool hasJustRestarted = false;

        while (filled < sampleCount)
        {
            int count = _decoder.Read(_samples, filled, sampleCount - filled);
            filled += count;

            if (count > 0)
            {
                hasJustRestarted = false;
                continue;
            }

            if (!isLooping)
                break;

            if (hasJustRestarted)
                throw Unreadable(_name);

            _decoder.Restart();
            hasJustRestarted = true;
        }

        return ToPcm16(filled);
    }

    public static SoundDecoder CreateDecoder(byte[] content) => content switch
    {
        [(byte)'O', (byte)'g', (byte)'g', (byte)'S', ..] => new VorbisDecoder(content),
        [(byte)'R', (byte)'I', (byte)'F', (byte)'F', ..] => new WavDecoder(content),
        _ => new Mp3Decoder(content)
    };

    private static GameFileException FindProblem(SoundDecoder decoder, string name)
    {
        if (decoder.Length <= 0)
            return Unreadable(name);

        if (decoder.Channels > 2)
            return new GameFileException($"The sound '{name}' has {decoder.Channels} channels; only mono and stereo work.");

        return decoder.SampleRate is >= MinSampleRate and <= MaxSampleRate
            ? null
            : new GameFileException(
                $"The sound '{name}' has a sample rate of {decoder.SampleRate} Hz; only {MinSampleRate} to {MaxSampleRate} Hz work.");
    }

    private byte[] ToPcm16(int sampleCount)
    {
        var bytes = new byte[sampleCount * sizeof(short)];

        for (int index = 0; index < sampleCount; index++)
        {
            var sample = (short)(Math.Clamp(_samples[index], -1f, 1f) * short.MaxValue);
            BitConverter.TryWriteBytes(bytes.AsSpan(index * sizeof(short)), sample);
        }

        return bytes;
    }

    private static GameFileException Unreadable(string name)
    {
        return new GameFileException($"The sound '{name}' can't be read. Ogg Vorbis, MP3 and WAV files work.");
    }
}
