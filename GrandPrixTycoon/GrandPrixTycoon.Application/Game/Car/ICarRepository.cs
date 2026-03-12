using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Application.Game.Car;

public interface ICarRepository
{
    // ── Parts ──────────────────────────────────────────────────────────────────

    /// <summary>Returns the latest version of each part category for a team.</summary>
    Task<IReadOnlyList<PartSpec>> GetPartsForTeamAsync(
        Guid gameId, int teamId, CancellationToken ct = default);

    /// <summary>Returns all part versions for a team.</summary>
    Task<IReadOnlyList<PartSpec>> GetPartHistoryForTeamAsync(
        Guid gameId, int teamId, CancellationToken ct = default);

    /// <summary>Returns all part records across all teams (used for seed check).</summary>
    Task<IReadOnlyList<PartSpec>> GetAllPartsAsync(
        Guid gameId, CancellationToken ct = default);

    Task AddPartAsync(Guid gameId, PartSpec part, CancellationToken ct = default);

    Task UpdatePartAsync(Guid gameId, PartSpec part, CancellationToken ct = default);

    // ── Projects ───────────────────────────────────────────────────────────────

    Task<IReadOnlyList<DevelopmentProject>> GetProjectsForTeamAsync(
        Guid gameId, int teamId,
        ProjectStatus? statusFilter = null,
        CancellationToken ct = default);

    /// <summary>Returns all active projects across all teams (used during time advance).</summary>
    Task<IReadOnlyList<DevelopmentProject>> GetAllActiveProjectsAsync(
        Guid gameId, CancellationToken ct = default);

    Task<DevelopmentProject?> GetProjectByIdAsync(
        Guid gameId, Guid projectId, CancellationToken ct = default);

    Task AddProjectAsync(Guid gameId, DevelopmentProject project, CancellationToken ct = default);

    Task UpdateProjectAsync(Guid gameId, DevelopmentProject project, CancellationToken ct = default);
}
