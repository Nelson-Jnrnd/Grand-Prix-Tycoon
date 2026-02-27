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
        /// Gets the list of all series that have driver entries.
        /// </summary>
        Task<IReadOnlyList<SeriesFilterItem>> GetAllSeriesAsync(CancellationToken ct = default);

        /// <summary>
        /// Gets the most recent season ID across all series.
        /// </summary>
        Task<int?> GetMostRecentSeasonIdAsync(CancellationToken ct = default);

        /// <summary>
        /// Gets the most recent year across all series.
        /// </summary>
        Task<int?> GetMostRecentYearAsync(CancellationToken ct = default);

        /// <summary>
        /// Gets the driver list with optional filtering and sorting.
        /// </summary>
        /// <param name="query">Search parameters including filters and sort options.</param>
        /// <param name="ct">Cancellation token.</param>
        Task<IReadOnlyList<DriverListItem>> GetDriversAsync(DriverIndexQuery query, CancellationToken ct = default);

        /// <summary>
        /// Gets a paginated driver list with total count for efficient pagination.
        /// </summary>
        /// <param name="query">Search parameters including filters, sort options, offset, and limit.</param>
        /// <param name="ct">Cancellation token.</param>
        Task<DriverIndexResult> GetDriversPagedAsync(DriverIndexQuery query, CancellationToken ct = default);
    }

    /// <summary>
    /// Represents a series option for filtering.
    /// </summary>
    public sealed record SeriesFilterItem(int Id, string Name);

    /// <summary>
    /// Query parameters for the Driver Index page.
    /// </summary>
    public sealed record DriverIndexQuery(
        string? SearchTerm = null,
        string? NationalityFilter = null,
        int? SeriesFilter = null,
        bool SeriesFilterNone = false,
        bool ActiveInSeasonOnly = false,
        int? ActiveInLastNYears = null,
        int? SeasonId = null,
        DriverSortOption SortBy = DriverSortOption.NameAsc,
        DateOnly? CurrentDate = null,
        int? Offset = null,
        int? Limit = null);

    /// <summary>
    /// Result of a paginated driver query.
    /// </summary>
    public sealed record DriverIndexResult(
        IReadOnlyList<DriverListItem> Drivers,
        int TotalCount);

    /// <summary>
    /// Sort options for the Driver Index page.
    /// </summary>
    public enum DriverSortOption
    {
        NameAsc,
        NameDesc,
        FirstNameAsc,
        FirstNameDesc,
        LastNameAsc,
        LastNameDesc,
        MostRecentlyActive,
        WinsDesc,
        PodiumsDesc,
        AgeAsc,
        AgeDesc,
        CurrentSeries,
        CurrentTeam,
        Nationality
    }
}
