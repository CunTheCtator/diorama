using System;
using System.Collections.Concurrent;
using System.Threading;

namespace Diorama;

internal sealed class PluginContext : SynchronizationContext
{
    private readonly ConcurrentQueue<Action> _posted = new();

    private volatile bool _isStopped;

    public PluginCall Call { get; }

    public PluginContext(PluginCall call)
    {
        Call = call;
    }

    public override void Post(SendOrPostCallback callback, object state) => _posted.Enqueue(() => callback(state));

    public override SynchronizationContext CreateCopy() => this;

    public void RunPosted(PluginHost host)
    {
        for (int count = _posted.Count; count > 0 && !_isStopped && _posted.TryDequeue(out Action action); count--)
            host.Run(Call, action);
    }

    public void Stop() => _isStopped = true;
}
