using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Teams
{
    /// <summary>
    /// Provides data for the Team Index page with filtering and sorting.
    /// </summary>
    public interface ITeamIndexService
    {
        /// <summary>
        /// Gets the list of all unique countries in the teams table.
        /// </summary>
        Task<IReadOnlyList<string>> GetAllCountriesAsync(CancellationToken ct = default);

        /// <summary>
        /// Gets the most recent season ID across all series.
        /// </summary>
        Task<int?> GetMostRecentSeasonIdAsync(CancellationToken ct = default);

        /// <summary>
        /// Gets the team list with optional filtering and sorting.
        /// </summary>
        /// <param name="query">Search parameters including filters and sort options.</param>
        /// <param name="ct">Cancellation token.</param>
        Task<IReadOnlyList<TeamListItem>> GetTeamsAsync(TeamIndexQuery query, CancellationToken ct = default);
    }

    /// <summary>
    /// Query parameters for the Team Index page.
    /// </summary>
    public sealed record TeamIndexQuery(
        string? SearchTerm = null,
        string? CountryFilter = null,
        bool ActiveInSeasonOnly = false,
        int? SeasonId = null,
        TeamSortOption SortBy = TeamSortOption.NameAsc);

    /// <summary>
    /// Sort options for the Team Index page.
    /// </summary>
    public enum TeamSortOption
    {
        NameAsc,
        NameDesc,
        MostRecentlyActive,
        WinsDesc,
        PodiumsDesc
    }
}
