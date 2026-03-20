using System.Threading;
using System.Windows.Threading;

namespace GrandPrixTycoon.TrackLayoutTool.Infrastructure;

internal sealed class SynchronizationContextUiDispatcher : IUiDispatcher
{
    private readonly Dispatcher _dispatcher;
    private readonly SynchronizationContext _synchronizationContext;

    public SynchronizationContextUiDispatcher(SynchronizationContext? synchronizationContext = null)
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        _synchronizationContext = synchronizationContext
            ?? SynchronizationContext.Current
            ?? new DispatcherSynchronizationContext(_dispatcher);
    }

    public Task InvokeAsync(Action action, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_dispatcher.CheckAccess())
        {
            ct.ThrowIfCancellationRequested();
            action();
            return Task.CompletedTask;
        }

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = ct.Register(() => tcs.TrySetCanceled(ct));

        _synchronizationContext.Post(_ =>
        {
            if (ct.IsCancellationRequested)
            {
                tcs.TrySetCanceled(ct);
                return;
            }

            try
            {
                action();
                tcs.TrySetResult();
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        }, null);

        return tcs.Task;
    }

    public async Task<T> InvokeAsync<T>(Func<T> action, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        T result = default!;
        await InvokeAsync(() => result = action(), ct).ConfigureAwait(false);
        return result;
    }
}
