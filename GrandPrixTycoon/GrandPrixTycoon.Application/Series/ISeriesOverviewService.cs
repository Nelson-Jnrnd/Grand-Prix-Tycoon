using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Series
{
    /// <summary>
    /// Provides data for the Series Overview page.
    /// </summary>
    public interface ISeriesOverviewService
    {
        /// <summary>
        /// Gets seasons for a series with their latest race information.
        /// </summary>
        Task<IReadOnlyList<SeasonListItem>> GetSeasonsForSeriesAsync(int seriesId, CancellationToken ct = default);

        /// <summary>
        /// Gets statistics for the latest season of a series.
        /// </summary>
        Task<LatestSeasonStats> GetLatestSeasonStatsAsync(int seriesId, CancellationToken ct = default);
    }
}
