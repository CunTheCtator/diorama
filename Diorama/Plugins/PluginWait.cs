using System;
using System.Threading.Tasks;

namespace Diorama;

internal sealed class PluginWait
{
    private readonly TaskCompletionSource<float> _source = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Func<PluginFrame, bool> IsOver { get; }
    public bool TakesClick { get; }
    public Task<float> Task => _source.Task;

    public PluginWait(Func<PluginFrame, bool> isOver, bool takesClick)
    {
        IsOver = isOver;
        TakesClick = takesClick;
    }

    public void Finish(float seconds) => _source.SetResult(seconds);
}
