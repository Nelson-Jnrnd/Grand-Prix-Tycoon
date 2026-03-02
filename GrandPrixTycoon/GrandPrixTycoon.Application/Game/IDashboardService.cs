namespace GrandPrixTycoon.Application.Game;

public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync(Guid gameId, CancellationToken ct = default);
}
