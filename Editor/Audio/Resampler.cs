using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace Diorama.Editor;

public static class Resampler
{
    private const int LobeCount = 16;

    public static byte[] MakePlayable(byte[] content)
    {
        try
        {
            using SoundDecoder decoder = SoundFile.CreateDecoder(content);

            if (decoder.SampleRate <= SoundFile.MaxSampleRate || decoder.Channels > 2)
                return content;

            float[] samples = ReadAll(decoder);
            return CreateWav(Resample(samples, decoder.Channels, decoder.SampleRate), decoder.Channels);
        }
        catch (Exception)
        {
            return content;
        }
    }

    private static float[] ReadAll(SoundDecoder decoder)
    {
        var samples = new float[decoder.Length * decoder.Channels];
        int filled = 0;

        while (filled < samples.Length && decoder.Read(samples, filled, samples.Length - filled) is > 0 and int count)
            filled += count;

        return samples[..filled];
    }

    private static float[] Resample(float[] input, int channels, int sampleRate)
    {
        int divisor = (int)BigInteger.GreatestCommonDivisor(sampleRate, SoundFile.MaxSampleRate);
        int step = sampleRate / divisor;
        int phaseCount = SoundFile.MaxSampleRate / divisor;
        double width = (double)step / phaseCount;
        int radius = (int)Math.Ceiling(LobeCount * width);
        float[][] weights = Enumerable.Range(0, phaseCount)
            .Select(phase => CreateWeights((double)(phase * step % phaseCount) / phaseCount, width, radius))
            .ToArray();

        int inputLength = input.Length / channels;
        var output = new float[(long)inputLength * phaseCount / step * channels];

        for (int index = 0; index < output.Length; index++)
        {
            int frame = index / channels;
            int channel = index % channels;
            int first = (int)((long)frame * step / phaseCount) - radius;
            float[] phaseWeights = weights[frame % phaseCount];
            float sum = 0f;

            for (int offset = Math.Max(-first, 0); offset < phaseWeights.Length && first + offset < inputLength; offset++)
                sum += input[(first + offset) * channels + channel] * phaseWeights[offset];

            output[index] = sum;
        }

        return output;
    }

    private static float[] CreateWeights(double fraction, double width, int radius)
    {
        double[] weights = Enumerable.Range(-radius, radius * 2 + 2)
            .Select(offset => (offset - fraction) / width)
            .Select(distance => Math.Abs(distance) < LobeCount ? Sinc(distance) * Sinc(distance / LobeCount) : 0)
            .ToArray();
        double total = weights.Sum();

        return Array.ConvertAll(weights, weight => (float)(weight / total));
    }

    private static double Sinc(double value)
    {
        return Math.Abs(value) < 1e-9 ? 1 : Math.Sin(Math.PI * value) / (Math.PI * value);
    }

    private static byte[] CreateWav(float[] samples, int channels)
    {
        const int SampleSize = sizeof(short);
        int dataSize = samples.Length * SampleSize;

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataSize);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(SoundFile.MaxSampleRate);
        writer.Write(SoundFile.MaxSampleRate * channels * SampleSize);
        writer.Write((short)(channels * SampleSize));
        writer.Write((short)(SampleSize * 8));
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataSize);

        foreach (float sample in samples)
            writer.Write((short)MathF.Round(Math.Clamp(sample, -1f, 1f) * short.MaxValue));

        return stream.ToArray();
    }
}
