using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Diorama.Editor;

public sealed class LinePreview : IDisposable
{
    private const int MaxFailures = 3;
    private const double Dpi = 96;

    private readonly NovelFolder _novel;

    private PreviewProcess _process;
    private NovelFile _file;
    private int _line;
    private PreviewSample _sample;
    private int _requestId;
    private int _failureCount;
    private bool _isWaiting;
    private bool _hasChanged;
    private bool _hasNewTexts = true;
    private bool _isQueued;
    private bool _isDisposed;

    public WriteableBitmap Picture { get; private set; }
    public PreviewReply Reply { get; private set; }
    public bool HasFailed => _failureCount >= MaxFailures;

    public event Action Changed;

    public LinePreview(NovelFolder novel)
    {
        _novel = novel;
    }

    public void ShowLine(NovelFile file, int line)
    {
        if (file == _file && line == _line && _sample is null)
            return;

        _sample = null;
        _file = file;
        _line = line;
        Queue();
    }

    public void ShowSample(PreviewSample sample)
    {
        if (sample == _sample)
            return;

        _sample = sample;
        Queue();
    }

    public void RefreshTexts()
    {
        _hasNewTexts = true;
        Queue();
    }

    public void Dispose()
    {
        _isDisposed = true;
        _process?.Dispose();
        Picture?.Dispose();
    }

    private void Queue()
    {
        _hasChanged = true;

        if (_isQueued)
            return;

        _isQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _isQueued = false;
            SendNext();
        }, DispatcherPriority.Background);
    }

    private void SendNext()
    {
        if (_isDisposed || _isWaiting || !_hasChanged || _file is null && _sample is null || HasFailed)
            return;

        _process ??= StartProcess();

        if (_process is null)
            return;

        IReadOnlyDictionary<string, string> texts = _hasNewTexts
            ? _novel.Files.Where(file => !file.IsPlugin && !file.IsPluginContent).ToDictionary(file => file.Name, file => file.Text)
            : null;

        _isWaiting = true;
        _hasChanged = false;
        _hasNewTexts = false;
        _process.Send(new PreviewRequest(++_requestId, _file?.Name, _line, texts, _sample));
    }

    private PreviewProcess StartProcess()
    {
        PreviewProcess process = PreviewProcess.Start(_novel.GameDirectory);
        _hasNewTexts = true;

        if (process is null)
        {
            _failureCount = MaxFailures;
            Changed?.Invoke();
            return null;
        }

        process.Answered += OnAnswered;
        process.Stopped += OnStopped;
        return process;
    }

    private void OnAnswered(PreviewReply reply, byte[] pixels)
    {
        Reply = reply;
        _failureCount = 0;

        if (reply.Id == _requestId)
            _isWaiting = false;

        if (pixels.Length > 0)
            ShowPicture(reply, pixels);

        Changed?.Invoke();
        SendNext();
    }

    private void OnStopped()
    {
        _process.Dispose();
        _process = null;
        _isWaiting = false;
        _failureCount++;
        Changed?.Invoke();
        Queue();
    }

    private void ShowPicture(PreviewReply reply, byte[] pixels)
    {
        WriteableBitmap old = Picture;
        var picture = new WriteableBitmap(new PixelSize(reply.Width, reply.Height), new Vector(Dpi, Dpi), PixelFormat.Rgba8888, AlphaFormat.Opaque);
        int rowLength = reply.Width * PreviewReply.BytesPerPixel;

        using (ILockedFramebuffer buffer = picture.Lock())
        {
            for (int row = 0; row < reply.Height; row++)
                Marshal.Copy(pixels, row * rowLength, buffer.Address + row * buffer.RowBytes, rowLength);
        }

        Picture = picture;
        Changed?.Invoke();
        old?.Dispose();
    }
}
