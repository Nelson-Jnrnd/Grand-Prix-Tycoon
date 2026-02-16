using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Teams
{
    /// <summary>
    /// Provides data for the Team Profile page.
    /// </summary>
    public interface ITeamProfileService
    {
        /// <summary>
        /// Gets the team header information by team ID.
        /// </summary>
        Task<TeamProfileHeader?> GetTeamHeaderAsync(int teamId, int? seasonId = null, CancellationToken ct = default);

        /// <summary>
        /// Gets the team header information by team_norm (fallback lookup).
        /// </summary>
        Task<TeamProfileHeader?> GetTeamHeaderByNormAsync(string teamNorm, int? seasonId = null, CancellationToken ct = default);

        /// <summary>
        /// Gets the season summary statistics for a team in a specific season.
        /// </summary>
        Task<TeamSeasonSummary?> GetSeasonSummaryAsync(int teamId, int seasonId, CancellationToken ct = default);

        /// <summary>
        /// Gets the season summary statistics for a team by team_norm in a specific season.
        /// </summary>
        Task<TeamSeasonSummary?> GetSeasonSummaryByNormAsync(string teamNorm, int seasonId, CancellationToken ct = default);

        /// <summary>
        /// Gets the most recent season where the team has any entries.
        /// </summary>
        Task<int?> GetMostRecentSeasonWithEntriesAsync(int teamId, CancellationToken ct = default);

        /// <summary>
        /// Gets the most recent season where the team (by norm) has any entries.
        /// </summary>
        Task<int?> GetMostRecentSeasonWithEntriesByNormAsync(string teamNorm, CancellationToken ct = default);

        /// <summary>
        /// Gets the last N race results (form) for a team in a specific season.
        /// </summary>
        Task<IReadOnlyList<TeamFormRow>> GetFormAsync(int teamId, int seasonId, int count = 5, CancellationToken ct = default);

        /// <summary>
        /// Gets the last N race results (form) for a team by team_norm in a specific season.
        /// </summary>
        Task<IReadOnlyList<TeamFormRow>> GetFormByNormAsync(string teamNorm, int seasonId, int count = 5, CancellationToken ct = default);

        /// <summary>
        /// Gets all race results for a team with optional filtering.
        /// </summary>
        Task<IReadOnlyList<TeamResultRow>> GetResultsAsync(TeamResultsQuery query, CancellationToken ct = default);

        /// <summary>
        /// Gets the list of seasons where the team has entries (for season selector).
        /// </summary>
        Task<IReadOnlyList<TeamSeasonOption>> GetSeasonsWithEntriesAsync(int teamId, CancellationToken ct = default);

        /// <summary>
        /// Gets the list of seasons where the team (by norm) has entries (for season selector).
        /// </summary>
        Task<IReadOnlyList<TeamSeasonOption>> GetSeasonsWithEntriesByNormAsync(string teamNorm, CancellationToken ct = default);

        /// <summary>
        /// Gets the lineup (entries with drivers) for a team in a specific season.
        /// </summary>
        Task<IReadOnlyList<TeamLineupEntry>> GetLineupAsync(int teamId, int seasonId, CancellationToken ct = default);

        /// <summary>
        /// Gets the lineup (entries with drivers) for a team by team_norm in a specific season.
        /// </summary>
        Task<IReadOnlyList<TeamLineupEntry>> GetLineupByNormAsync(string teamNorm, int seasonId, CancellationToken ct = default);

        /// <summary>
        /// Gets the season participation history for a team.
        /// </summary>
        Task<IReadOnlyList<TeamHistoryEntry>> GetHistoryAsync(int teamId, CancellationToken ct = default);

        /// <summary>
        /// Gets the season participation history for a team by team_norm.
        /// </summary>
        Task<IReadOnlyList<TeamHistoryEntry>> GetHistoryByNormAsync(string teamNorm, CancellationToken ct = default);

        /// <summary>
        /// Searches for teams by name (for the comparison dropdown).
        /// </summary>
        Task<IReadOnlyList<TeamSearchResult>> SearchTeamsAsync(string searchTerm, int maxResults = 20, CancellationToken ct = default);
    }

    /// <summary>
    /// Query parameters for team results.
    /// </summary>
    public sealed record TeamResultsQuery(
        int? TeamId = null,
        string? TeamNorm = null,
        int? SeasonId = null,
        TeamResultFilter Filter = TeamResultFilter.All);

    /// <summary>
    /// Filter options for team results.
    /// </summary>
    public enum TeamResultFilter
    {
        All,
        ClassifiedOnly,
        NonClassifiedOnly
    }

    /// <summary>
    /// Season option for dropdowns.
    /// </summary>
    public sealed record TeamSeasonOption(
        int SeasonId,
        int Year,
        int SeriesId,
        string SeriesName);

    /// <summary>
    /// Search result for team comparison dropdown.
    /// </summary>
    public sealed record TeamSearchResult(
        int? TeamId,
        string? TeamNorm,
        string TeamName,
        string? Country);
}
