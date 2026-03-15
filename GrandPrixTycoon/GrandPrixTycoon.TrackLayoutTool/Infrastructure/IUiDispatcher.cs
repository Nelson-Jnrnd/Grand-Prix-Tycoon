using System.Threading;

namespace GrandPrixTycoon.TrackLayoutTool.Infrastructure;

public interface IUiDispatcher
{
    Task InvokeAsync(Action action, CancellationToken ct = default);
    Task<T> InvokeAsync<T>(Func<T> action, CancellationToken ct = default);
}
