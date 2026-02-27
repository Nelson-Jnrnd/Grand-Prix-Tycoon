using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Drivers
{
    /// <summary>
    /// Provides data for the Driver Profile page.
    /// </summary>
    public interface IDriverProfileService
    {
        /// <summary>
        /// Gets the driver header information by page ID.
        /// </summary>
        Task<DriverProfileHeader?> GetDriverHeaderAsync(long pageId, int? seasonId = null, CancellationToken ct = default);

        /// <summary>
        /// Gets the season summary statistics for a driver in a specific season.
        /// </summary>
        Task<DriverSeasonSummary?> GetSeasonSummaryAsync(long pageId, int seasonId, CancellationToken ct = default);

        /// <summary>
        /// Gets the most recent season where the driver has any results.
        /// </summary>
        Task<int?> GetMostRecentSeasonWithResultsAsync(long pageId, CancellationToken ct = default);

        /// <summary>
        /// Gets the last N race results (form) for a driver in a specific season.
        /// </summary>
        Task<IReadOnlyList<DriverFormRow>> GetFormAsync(long pageId, int seasonId, int count = 5, CancellationToken ct = default);

        /// <summary>
        /// Gets all race results for a driver with optional filtering.
        /// </summary>
        Task<IReadOnlyList<DriverResultRow>> GetResultsAsync(DriverResultsQuery query, CancellationToken ct = default);

        /// <summary>
        /// Gets the list of seasons where the driver has results (for season selector).
        /// </summary>
        Task<IReadOnlyList<SeasonOption>> GetSeasonsWithResultsAsync(long pageId, CancellationToken ct = default);

        /// <summary>
        /// Gets the season participation history for a driver (via entry_drivers).
        /// </summary>
        Task<IReadOnlyList<DriverSeasonEntry>> GetSeasonParticipationAsync(long pageId, CancellationToken ct = default);

        /// <summary>
        /// Searches for drivers by name (for the comparison dropdown).
        /// </summary>
        Task<IReadOnlyList<DriverSearchResult>> SearchDriversAsync(string searchTerm, int maxResults = 20, CancellationToken ct = default);
    }

    /// <summary>
    /// Query parameters for driver results.
    /// </summary>
    public sealed record DriverResultsQuery(
        long PageId,
        int? SeasonId = null,
        ResultFilter Filter = ResultFilter.All);

    /// <summary>
    /// Filter options for driver results.
    /// </summary>
    public enum ResultFilter
    {
        All,
        ClassifiedOnly,
        NonClassifiedOnly
    }

    /// <summary>
    /// Season option for dropdowns.
    /// </summary>
    public sealed record SeasonOption(
        int SeasonId,
        int Year,
        string SeriesName);

    /// <summary>
    /// Search result for driver comparison dropdown.
    /// </summary>
    public sealed record DriverSearchResult(
        long? PageId,
        string DriverName,
        string? Nationality);
}
