using System;
using System.Linq;

namespace Diorama;

public sealed class TextReveal
{
    private readonly StyledText _text;
    private readonly int _length;

    private float _position;
    private float _pauseSeconds;
    private int _nextStop;
    private int _readUntil;

    public int Count => (int)_position;
    public int UnreadCount => Count - _readUntil;
    public bool IsWaitingForClick { get; private set; }
    public bool IsRevealing =>
        IsWaitingForClick || _pauseSeconds > 0f || _position < _length || _nextStop < _text.Stops.Count;

    public TextReveal(StyledText text, int start = 0)
    {
        _text = text;
        _length = text.Characters.Length;
        _position = start;
        _readUntil = start;
    }

    public void Update(float seconds, float speed)
    {
        while (IsRevealing && !IsWaitingForClick)
        {
            if (_pauseSeconds > 0f)
            {
                float waited = Math.Min(_pauseSeconds, seconds);
                _pauseSeconds -= waited;
                seconds -= waited;

                if (_pauseSeconds > 0f)
                    return;
            }
            else if (_nextStop < _text.Stops.Count && _text.Stops[_nextStop].Index <= _position)
            {
                TextStop stop = _text.Stops[_nextStop++];
                IsWaitingForClick = stop.WaitsForClick;
                _pauseSeconds = stop.Seconds ?? 0f;
            }
            else if (!TryType(ref seconds, speed))
            {
                return;
            }
        }
    }

    public void Hurry()
    {
        if (IsWaitingForClick)
        {
            IsWaitingForClick = false;
            _readUntil = Count;
            return;
        }

        _pauseSeconds = 0f;

        while (_nextStop < _text.Stops.Count)
        {
            TextStop stop = _text.Stops[_nextStop++];

            if (!stop.WaitsForClick)
                continue;

            _position = stop.Index;
            IsWaitingForClick = true;
            return;
        }

        _position = _length;
    }

    public void Finish()
    {
        _position = _length;
        _nextStop = _text.Stops.Count;
        _pauseSeconds = 0f;
        IsWaitingForClick = false;
    }

    private bool TryType(ref float seconds, float speed)
    {
        TextRun run = _text.Runs.First(run => run.End > _position);
        float end = _nextStop < _text.Stops.Count ? Math.Min(run.End, _text.Stops[_nextStop].Index) : run.End;

        if (speed <= 0f)
        {
            _position = end;
            return true;
        }

        float rate = speed * run.Look.Speed;
        float neededSeconds = (end - _position) / rate;

        if (neededSeconds > seconds)
        {
            _position += seconds * rate;
            return false;
        }

        _position = end;
        seconds -= neededSeconds;
        return true;
    }
}
