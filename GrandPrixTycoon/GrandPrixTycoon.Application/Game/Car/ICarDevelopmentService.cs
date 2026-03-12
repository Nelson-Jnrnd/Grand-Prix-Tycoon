using GrandPrixTycoon.Application.Game;

namespace GrandPrixTycoon.Application.Game.Car;

public interface ICarDevelopmentService : IDevelopmentTimeProcessor
{
    /// <summary>Car performance overview for the player's team.</summary>
    Task<CarOverviewVm> GetCarOverviewAsync(Guid gameId, CancellationToken ct = default);

    /// <summary>Full development page data: active/completed projects, capacity, launch options.</summary>
    Task<DevelopmentPageVm> GetDevelopmentPageAsync(Guid gameId, CancellationToken ct = default);

    /// <summary>
    /// Launches a new development project. Records 30% upfront cost via the finance system.
    /// Returns the new project ID.
    /// </summary>
    Task<Guid> LaunchProjectAsync(Guid gameId, LaunchProjectRequest request, CancellationToken ct = default);

    /// <summary>Cancels an active project. No cost refund.</summary>
    Task CancelProjectAsync(Guid gameId, Guid projectId, CancellationToken ct = default);

    /// <summary>Returns the player team's remaining development capacity points.</summary>
    Task<int> GetAvailableCapacityAsync(Guid gameId, CancellationToken ct = default);
}
