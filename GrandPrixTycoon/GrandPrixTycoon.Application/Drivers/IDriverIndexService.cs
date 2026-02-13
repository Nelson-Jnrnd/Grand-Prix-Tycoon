using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Drivers
{
    /// <summary>
    /// Provides data for the Driver Index page with filtering and sorting.
    /// </summary>
    public interface IDriverIndexService
    {
        /// <summary>
        /// Gets the list of all unique nationalities in the database.
        /// </summary>
        Task<IReadOnlyList<string>> GetAllNationalitiesAsync(CancellationToken ct = default);

        /// <summary>
        /// Gets the most recent season ID across all series.
        /// </summary>
        Task<int?> GetMostRecentSeasonIdAsync(CancellationToken ct = default);

        /// <summary>
        /// Gets the driver list with optional filtering and sorting.
        /// </summary>
        /// <param name="query">Search parameters including filters and sort options.</param>
        /// <param name="ct">Cancellation token.</param>
        Task<IReadOnlyList<DriverListItem>> GetDriversAsync(DriverIndexQuery query, CancellationToken ct = default);
    }

    /// <summary>
    /// Query parameters for the Driver Index page.
    /// </summary>
    public sealed record DriverIndexQuery(
        string? SearchTerm = null,
        string? NationalityFilter = null,
        bool ActiveInSeasonOnly = false,
        int? SeasonId = null,
        DriverSortOption SortBy = DriverSortOption.NameAsc,
        DateOnly? CurrentDate = null);

    /// <summary>
    /// Sort options for the Driver Index page.
    /// </summary>
    public enum DriverSortOption
    {
        NameAsc,
        NameDesc,
        MostRecentlyActive,
        WinsDesc,
        PodiumsDesc,
        AgeAsc,
        AgeDesc,
        CurrentSeries
    }
}
