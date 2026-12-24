using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Diorama;

public sealed class PreviewServer
{
    private const int MillisecondsBetweenScans = 300;

    private readonly BlockingCollection<PreviewRequest> _requests = new();
    private readonly Stream _output = Console.OpenStandardOutput();
    private readonly DioramaEngine _engine;

    private PreviewServer(DioramaEngine engine)
    {
        _engine = engine;
    }

    public static void Run()
    {
        Console.SetOut(Console.Error);
        MacBackground.HideFromDock();

        using var engine = new DioramaEngine();
        engine.RunOneFrame();
        new PreviewServer(engine).AnswerRequests();
    }

    private void AnswerRequests()
    {
        new Thread(ReadRequests) { IsBackground = true }.Start();
        PreviewRequest last = null;

        while (!_requests.IsCompleted)
        {
            bool isNew = _requests.TryTake(out PreviewRequest request, MillisecondsBetweenScans);

            if (isNew)
                last = request;

            if (_engine.TakePreviewChanges() && last is not null || isNew)
                Answer(last);
        }
    }

    private void ReadRequests()
    {
        using var reader = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);

        while (reader.ReadLine() is string line)
            _requests.Add(JsonSerializer.Deserialize<PreviewRequest>(line));

        _requests.CompleteAdding();
    }

    private void Answer(PreviewRequest request)
    {
        PreviewReply reply;
        byte[] pixels = Array.Empty<byte>();

        try
        {
            if (request.Texts is not null)
                _engine.SetPreviewTexts(request.Texts);

            PreviewPicture picture;
            int line = 0;
            string music = null;
            string problem;

            if (request.Sample is PreviewSample sample)
                (picture, problem) = _engine.DrawPreview(sample);
            else
                (picture, line, music, problem) = _engine.DrawPreview(request.FileName, request.Line);

            reply = new PreviewReply(request.Id, line, music, problem, picture.Size.X, picture.Size.Y);
            pixels = picture.Pixels;
        }
        catch (Exception exception)
        {
            reply = new PreviewReply(request.Id, request.Line, null, exception.Message, 0, 0);
        }

        _output.Write(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(reply) + "\n"));
        _output.Write(pixels);
        _output.Flush();
    }
}
