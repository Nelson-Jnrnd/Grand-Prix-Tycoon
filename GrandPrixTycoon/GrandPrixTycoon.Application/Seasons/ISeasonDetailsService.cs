using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Seasons
{
    public interface ISeasonDetailsService
    {
        Task<SeasonSummary?> GetSeasonSummaryAsync(int seasonId, CancellationToken ct = default);

        Task<IReadOnlyList<CalendarItem>> GetCalendarAsync(int seasonId, CancellationToken ct = default);

        Task<IReadOnlyList<DriverStandingRow>> GetDriverStandingsAsync(int seasonId, CancellationToken ct = default);

        Task<IReadOnlyList<TeamStandingRow>> GetTeamStandingsAsync(int seasonId, CancellationToken ct = default);

        Task<IReadOnlyList<EntryWithDrivers>> GetEntriesAsync(int seasonId, CancellationToken ct = default);
    }
}
