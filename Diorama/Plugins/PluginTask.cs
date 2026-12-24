using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Diorama;

internal sealed class PluginTask
{
    private readonly List<PluginWait> _waits = new();

    private Task _task;

    public PluginContext Context { get; }
    public PluginCall Call => Context.Call;
    public bool IsStopped { get; private set; }
    public bool IsCompleted => _task?.IsCompleted == true;

    public PluginTask(PluginCall command)
    {
        Context = new PluginContext(command with { IsCommand = false, Task = this });
    }

    public void Start(Func<Task> start)
    {
        _task = start() ?? throw new InvalidOperationException("the method returned null instead of a Task");
    }

    public Task<float> Wait(Func<PluginFrame, bool> isOver, bool takesClick = false)
    {
        var wait = new PluginWait(isOver, takesClick);
        _waits.Add(wait);
        return wait.Task;
    }

    public bool Continue(PluginFrame frame)
    {
        PluginWait[] finished = _waits.ToArray().Where(wait => wait.IsOver(frame)).ToArray();
        _waits.RemoveAll(finished.Contains);

        foreach (PluginWait wait in finished)
            wait.Finish(frame.Seconds);

        return frame.IsClicked && finished.Any(wait => wait.TakesClick);
    }

    public void Stop()
    {
        IsStopped = true;
        Context.Stop();
        _waits.Clear();
    }

    public void ThrowProblem() => _task.GetAwaiter().GetResult();
}
