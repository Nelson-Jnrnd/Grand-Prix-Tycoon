using GrandPrixTycoon.Application.Game.RaceWeekend;

namespace GrandPrixTycoon.Application.Game.Drivers;

public interface IDriverInsightService
{
    Task<WeekendDriverDebrief?> PublishWeekendInsightsAsync(
        Guid gameId,
        int teamId,
        WeekendDriverDebrief? debrief,
        CancellationToken ct = default);

    Task<TeamDriverInsightsVm> GetTeamInsightsAsync(Guid gameId, CancellationToken ct = default);
}
