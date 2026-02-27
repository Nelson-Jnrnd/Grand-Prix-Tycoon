using System.Collections.Immutable;
using System.Text;
using GrandPrixTycoon.Application.Teams;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Teams
{
    public sealed class SqliteTeamIndexService : ITeamIndexService
    {
        private readonly string _databasePath;

        public SqliteTeamIndexService(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
        }

        public async Task<IReadOnlyList<string>> GetAllCountriesAsync(CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string query = @"
                SELECT DISTINCT country
                FROM teams
                WHERE country IS NOT NULL AND country != ''
                ORDER BY country ASC";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<string>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(reader.GetString(0));
            }
            return builder.ToImmutable();
        }

        public async Task<int?> GetMostRecentSeasonIdAsync(CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string query = @"SELECT id FROM seasons ORDER BY year DESC LIMIT 1";

            await using var command = new SqliteCommand(query, connection);
            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? null : Convert.ToInt32(result);
        }

        public async Task<IReadOnlyList<TeamListItem>> GetTeamsAsync(TeamIndexQuery query, CancellationToken ct = default)
        {
            var result = await GetTeamsPagedAsync(query, ct).ConfigureAwait(false);
            return result.Teams;
        }

        public async Task<TeamIndexResult> GetTeamsPagedAsync(TeamIndexQuery query, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // Run count and data queries in parallel
            var countTask = GetTotalCountAsync(connection, query, ct);
            var dataTask = GetTeamDataAsync(connection, query, ct);

            await Task.WhenAll(countTask, dataTask).ConfigureAwait(false);

            return new TeamIndexResult(await dataTask, await countTask);
        }

        private async Task<int> GetTotalCountAsync(SqliteConnection connection, TeamIndexQuery query, CancellationToken ct)
        {
            var (sql, parameters) = BuildQuery(query, countOnly: true);

            await using var command = new SqliteCommand(sql, connection);
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? 0 : Convert.ToInt32(result);
        }

        private async Task<IReadOnlyList<TeamListItem>> GetTeamDataAsync(SqliteConnection connection, TeamIndexQuery query, CancellationToken ct)
        {
            var (sql, parameters) = BuildQuery(query, countOnly: false);

            await using var command = new SqliteCommand(sql, connection);
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<TeamListItem>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new TeamListItem(
                    TeamId: reader.IsDBNull(0) ? null : reader.GetInt32(0),
                    TeamNorm: reader.IsDBNull(1) ? null : reader.GetString(1),
                    TeamName: reader.IsDBNull(2) ? "Unknown Team" : reader.GetString(2),
                    Country: reader.IsDBNull(3) ? null : reader.GetString(3),
                    Base: reader.IsDBNull(4) ? null : reader.GetString(4),
                    PhotoUrl: reader.IsDBNull(5) ? null : reader.GetString(5),
                    LastSeenYear: reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    CurrentSeasonEntries: reader.IsDBNull(7) ? 0 : reader.GetInt32(7),
                    CurrentSeasonWins: reader.IsDBNull(8) ? 0 : reader.GetInt32(8),
                    CurrentSeasonPodiums: reader.IsDBNull(9) ? 0 : reader.GetInt32(9)));
            }

            return builder.ToImmutable();
        }

        private (string Sql, List<(string Name, object Value)> Parameters) BuildQuery(TeamIndexQuery query, bool countOnly)
        {
            var parameters = new List<(string Name, object Value)>();
            var sql = new StringBuilder();

            // Unified approach: Start from entries, LEFT JOIN to teams for metadata
            // Group by team_id when available, otherwise by team_norm (for entry-only teams)
            // This prevents duplicates when same team_id has different team_norm values
            sql.AppendLine(@"
WITH base_teams AS (
    SELECT
        ent.team_id,
        CASE WHEN ent.team_id IS NULL THEN ent.team_norm END AS team_norm,
        MAX(COALESCE(t.name, ent.team_name, ent.team_norm)) AS team_name,
        MAX(t.country) AS country,
        MAX(t.base) AS base,
        MAX(t.photo_url) AS photo_url,
        MAX(s.year) AS last_seen_year
    FROM entries ent
    JOIN seasons s ON ent.season_id = s.id
    LEFT JOIN teams t ON ent.team_id = t.id
    WHERE (ent.team_id IS NOT NULL OR ent.team_norm IS NOT NULL)");

            // Search filter - search in team name from teams table or entry team_name
            if (!string.IsNullOrWhiteSpace(query.SearchTerm))
            {
                sql.AppendLine(@"    AND (t.name LIKE @searchTerm COLLATE NOCASE
         OR ent.team_name LIKE @searchTerm COLLATE NOCASE)");
                parameters.Add(("@searchTerm", $"%{query.SearchTerm}%"));
            }

            // Country filter - only applies to teams with metadata
            if (!string.IsNullOrWhiteSpace(query.CountryFilter))
            {
                sql.AppendLine("    AND t.country = @country");
                parameters.Add(("@country", query.CountryFilter));
            }

            // Active in last N years filter
            if (query.ActiveInLastNYears.HasValue)
            {
                sql.AppendLine("    AND s.year >= (SELECT MAX(year) FROM seasons) - @yearsBack");
                parameters.Add(("@yearsBack", query.ActiveInLastNYears.Value - 1));
            }

            sql.AppendLine("    GROUP BY ent.team_id, CASE WHEN ent.team_id IS NULL THEN ent.team_norm END");
            sql.AppendLine(")");

            // For count query, just count the base_teams
            if (countOnly)
            {
                sql.AppendLine("SELECT COUNT(*) FROM base_teams");
                return (sql.ToString(), parameters);
            }

            // For data query, add season stats if needed
            if (query.SeasonId.HasValue)
            {
                parameters.Add(("@seasonId", query.SeasonId.Value));
                sql.AppendLine(@",
season_stats AS (
    SELECT
        ent.team_id,
        CASE WHEN ent.team_id IS NULL THEN ent.team_norm END AS team_norm,
        COUNT(DISTINCT ent.id) AS entry_count,
        SUM(CASE WHEN res.position = '1' THEN 1 ELSE 0 END) AS wins,
        SUM(CASE WHEN res.position IN ('1', '2', '3') THEN 1 ELSE 0 END) AS podiums
    FROM entries ent
    JOIN entry_drivers ed ON ed.entry_id = ent.id
    LEFT JOIN results res ON res.entry_driver_id = ed.id
    LEFT JOIN races r ON res.race_id = r.id AND r.season_id = @seasonId
    WHERE ent.season_id = @seasonId
    GROUP BY ent.team_id, CASE WHEN ent.team_id IS NULL THEN ent.team_norm END
)");
            }

            // Main select
            sql.AppendLine(@"
SELECT
    bt.team_id,
    bt.team_norm,
    bt.team_name,
    bt.country,
    bt.base,
    bt.photo_url,
    bt.last_seen_year,");

            if (query.SeasonId.HasValue)
            {
                sql.AppendLine(@"    COALESCE(ss.entry_count, 0) AS entry_count,
    COALESCE(ss.wins, 0) AS wins,
    COALESCE(ss.podiums, 0) AS podiums
FROM base_teams bt
LEFT JOIN season_stats ss ON
    (bt.team_id IS NOT NULL AND ss.team_id = bt.team_id)
    OR (bt.team_id IS NULL AND ss.team_norm = bt.team_norm)");
            }
            else
            {
                sql.AppendLine(@"    0 AS entry_count,
    0 AS wins,
    0 AS podiums
FROM base_teams bt");
            }

            // Sorting
            sql.AppendLine(GetOrderByClause(query.SortBy));

            // Pagination
            if (query.Limit.HasValue)
            {
                sql.AppendLine($"LIMIT {query.Limit.Value}");
                if (query.Offset.HasValue && query.Offset.Value > 0)
                {
                    sql.AppendLine($"OFFSET {query.Offset.Value}");
                }
            }

            return (sql.ToString(), parameters);
        }

        private static string GetOrderByClause(TeamSortOption sortOption)
        {
            return sortOption switch
            {
                TeamSortOption.NameAsc => "ORDER BY team_name COLLATE NOCASE ASC",
                TeamSortOption.NameDesc => "ORDER BY team_name COLLATE NOCASE DESC",
                TeamSortOption.MostRecentlyActive => "ORDER BY last_seen_year DESC NULLS LAST, team_name COLLATE NOCASE ASC",
                TeamSortOption.WinsDesc => "ORDER BY wins DESC, team_name COLLATE NOCASE ASC",
                TeamSortOption.PodiumsDesc => "ORDER BY podiums DESC, team_name COLLATE NOCASE ASC",
                TeamSortOption.Country => "ORDER BY country COLLATE NOCASE ASC NULLS LAST, team_name COLLATE NOCASE ASC",
                _ => "ORDER BY team_name COLLATE NOCASE ASC"
            };
        }
    }
}
