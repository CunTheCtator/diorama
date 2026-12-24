using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Threading;
using Diorama.ReleaseBuilder;

namespace Diorama.Editor;

public sealed class PreviewProcess : IDisposable
{
    private static readonly UTF8Encoding Encoding = new(encoderShouldEmitUTF8Identifier: false);

    private readonly Process _process;
    private bool _isDisposed;

    public event Action<PreviewReply, byte[]> Answered;
    public event Action Stopped;

    private PreviewProcess(Process process)
    {
        _process = process;
    }

    public static PreviewProcess Start(string gameDirectory)
    {
        ProcessStartInfo startInfo = CommandLine.StartSelf(new[]
        {
            LaunchOptions.Play, LaunchOptions.Preview, LaunchOptions.Game, gameDirectory
        });
        startInfo.RedirectStandardInput = true;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        startInfo.StandardInputEncoding = Encoding;
        startInfo.CreateNoWindow = true;
        startInfo.Environment["SDL_MAC_BACKGROUND_APP"] = "1";

        try
        {
            var preview = new PreviewProcess(Process.Start(startInfo));
            preview._process.BeginErrorReadLine();
            Task.Run(preview.ReadAnswers);
            return preview;
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    public void Send(PreviewRequest request)
    {
        string line = JsonSerializer.Serialize(request);

        Task.Run(() =>
        {
            try
            {
                _process.StandardInput.WriteLine(line);
                _process.StandardInput.Flush();
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
            {
            }
        });
    }

    public void Dispose()
    {
        _isDisposed = true;

        try
        {
            _process.Kill();
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
        }

        _process.Dispose();
    }

    private void ReadAnswers()
    {
        try
        {
            using var output = new BufferedStream(_process.StandardOutput.BaseStream);

            while (ReadLine(output) is string line)
            {
                PreviewReply reply = JsonSerializer.Deserialize<PreviewReply>(line);
                var pixels = new byte[reply.Length];
                output.ReadExactly(pixels);
                Report(() => Answered?.Invoke(reply, pixels));
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or JsonException or InvalidOperationException)
        {
        }

        Report(() => Stopped?.Invoke());
    }

    private void Report(Action action) => Dispatcher.UIThread.Post(() =>
    {
        if (!_isDisposed)
            action();
    });

    private static string ReadLine(Stream stream)
    {
        var line = new List<byte>();

        for (int value = stream.ReadByte(); value != '\n'; value = stream.ReadByte())
        {
            if (value < 0)
                return null;

            line.Add((byte)value);
        }

        return Encoding.GetString(line.ToArray());
    }
}
