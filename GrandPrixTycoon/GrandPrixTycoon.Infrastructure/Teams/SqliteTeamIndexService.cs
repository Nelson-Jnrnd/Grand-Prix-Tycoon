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

            const string query = @"
                SELECT id
                FROM seasons
                ORDER BY year DESC
                LIMIT 1";

            await using var command = new SqliteCommand(query, connection);
            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? null : Convert.ToInt32(result);
        }

        public async Task<IReadOnlyList<TeamListItem>> GetTeamsAsync(TeamIndexQuery query, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var sql = new StringBuilder();

            // CTE: last_seen - most recent season each team appeared in
            sql.AppendLine(@"
WITH last_seen AS (
    SELECT
        COALESCE(ent.team_id, NULL) AS team_id,
        COALESCE(ent.team_norm, ent.team_name) AS team_norm,
        MAX(s.year) AS last_seen_year
    FROM entries ent
    JOIN seasons s ON ent.season_id = s.id
    GROUP BY COALESCE(ent.team_id, NULL), COALESCE(ent.team_norm, ent.team_name)
),");

            // CTE: season_entries - entry count for selected season
            if (query.SeasonId.HasValue)
            {
                sql.AppendLine(@"
season_entries AS (
    SELECT
        COALESCE(ent.team_id, NULL) AS team_id,
        COALESCE(ent.team_norm, ent.team_name) AS team_norm,
        COUNT(DISTINCT ent.id) AS entry_count
    FROM entries ent
    WHERE ent.season_id = @seasonId
    GROUP BY COALESCE(ent.team_id, NULL), COALESCE(ent.team_norm, ent.team_name)
),");
            }
            else
            {
                sql.AppendLine(@"
season_entries AS (
    SELECT NULL AS team_id, NULL AS team_norm, 0 AS entry_count WHERE 0
),");
            }

            // CTE: season_stats - wins/podiums for selected season
            if (query.SeasonId.HasValue)
            {
                sql.AppendLine(@"
season_stats AS (
    SELECT
        COALESCE(ent.team_id, NULL) AS team_id,
        COALESCE(ent.team_norm, ent.team_name) AS team_norm,
        SUM(CASE WHEN res.position = '1' THEN 1 ELSE 0 END) AS wins,
        SUM(CASE WHEN res.position IN ('1', '2', '3') THEN 1 ELSE 0 END) AS podiums
    FROM results res
    JOIN races r ON res.race_id = r.id
    JOIN entry_drivers ed ON res.entry_driver_id = ed.id
    JOIN entries ent ON ed.entry_id = ent.id
    WHERE r.season_id = @seasonId
    GROUP BY COALESCE(ent.team_id, NULL), COALESCE(ent.team_norm, ent.team_name)
),");
            }
            else
            {
                sql.AppendLine(@"
season_stats AS (
    SELECT NULL AS team_id, NULL AS team_norm, 0 AS wins, 0 AS podiums WHERE 0
),");
            }

            // CTE: active_in_season - teams active in selected season
            if (query.SeasonId.HasValue && query.ActiveInSeasonOnly)
            {
                sql.AppendLine(@"
active_teams AS (
    SELECT DISTINCT
        COALESCE(ent.team_id, NULL) AS team_id,
        COALESCE(ent.team_norm, ent.team_name) AS team_norm
    FROM entries ent
    WHERE ent.season_id = @seasonId
),");
            }
            else
            {
                sql.AppendLine(@"
active_teams AS (
    SELECT NULL AS team_id, NULL AS team_norm WHERE 0
),");
            }

            // Main query - union canonical teams with entry-only teams
            sql.AppendLine(@"
team_data AS (
    -- Canonical teams from teams table
    SELECT
        t.id AS team_id,
        NULL AS team_norm,
        t.name AS team_name,
        t.country,
        t.[base],
        t.photo_url,
        COALESCE(ls.last_seen_year, ls2.last_seen_year) AS last_seen_year,
        COALESCE(se.entry_count, se2.entry_count, 0) AS entry_count,
        COALESCE(ss.wins, ss2.wins, 0) AS wins,
        COALESCE(ss.podiums, ss2.podiums, 0) AS podiums
    FROM teams t
    LEFT JOIN last_seen ls ON ls.team_id = t.id
    LEFT JOIN last_seen ls2 ON ls2.team_norm = UPPER(TRIM(t.name)) AND ls2.team_id IS NULL
    LEFT JOIN season_entries se ON se.team_id = t.id
    LEFT JOIN season_entries se2 ON se2.team_norm = UPPER(TRIM(t.name)) AND se2.team_id IS NULL
    LEFT JOIN season_stats ss ON ss.team_id = t.id
    LEFT JOIN season_stats ss2 ON ss2.team_norm = UPPER(TRIM(t.name)) AND ss2.team_id IS NULL

    UNION ALL

    -- Entry-only teams (no canonical record)
    SELECT
        NULL AS team_id,
        ent.team_norm,
        COALESCE(ent.team_name, ent.team_norm) AS team_name,
        NULL AS country,
        NULL AS [base],
        NULL AS photo_url,
        ls.last_seen_year,
        COALESCE(se.entry_count, 0) AS entry_count,
        COALESCE(ss.wins, 0) AS wins,
        COALESCE(ss.podiums, 0) AS podiums
    FROM (
        SELECT DISTINCT team_norm, team_name
        FROM entries
        WHERE team_id IS NULL AND team_norm IS NOT NULL
    ) ent
    LEFT JOIN last_seen ls ON ls.team_norm = ent.team_norm AND ls.team_id IS NULL
    LEFT JOIN season_entries se ON se.team_norm = ent.team_norm AND se.team_id IS NULL
    LEFT JOIN season_stats ss ON ss.team_norm = ent.team_norm AND ss.team_id IS NULL
    WHERE NOT EXISTS (
        SELECT 1 FROM teams t WHERE UPPER(TRIM(t.name)) = ent.team_norm
    )
)
SELECT
    team_id,
    team_norm,
    team_name,
    country,
    [base],
    photo_url,
    last_seen_year,
    entry_count,
    wins,
    podiums
FROM team_data
WHERE team_name IS NOT NULL AND team_name != ''");

            // Apply search filter
            if (!string.IsNullOrWhiteSpace(query.SearchTerm))
            {
                sql.AppendLine("    AND team_name LIKE @searchTerm COLLATE NOCASE");
            }

            // Apply country filter (only for canonical teams)
            if (!string.IsNullOrWhiteSpace(query.CountryFilter))
            {
                sql.AppendLine("    AND country = @country");
            }

            // Apply active in season filter
            if (query.SeasonId.HasValue && query.ActiveInSeasonOnly)
            {
                sql.AppendLine(@"
    AND (
        EXISTS (SELECT 1 FROM active_teams at WHERE at.team_id = team_data.team_id AND team_data.team_id IS NOT NULL)
        OR EXISTS (SELECT 1 FROM active_teams at WHERE at.team_norm = team_data.team_norm AND team_data.team_id IS NULL)
    )");
            }

            // Apply sorting
            sql.AppendLine(GetOrderByClause(query.SortBy));

            await using var command = new SqliteCommand(sql.ToString(), connection);

            if (query.SeasonId.HasValue)
            {
                command.Parameters.AddWithValue("@seasonId", query.SeasonId.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.SearchTerm))
            {
                command.Parameters.AddWithValue("@searchTerm", $"%{query.SearchTerm}%");
            }

            if (!string.IsNullOrWhiteSpace(query.CountryFilter))
            {
                command.Parameters.AddWithValue("@country", query.CountryFilter);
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
                    CurrentSeasonEntries: reader.GetInt32(7),
                    CurrentSeasonWins: reader.GetInt32(8),
                    CurrentSeasonPodiums: reader.GetInt32(9)));
            }

            return builder.ToImmutable();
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
                _ => "ORDER BY team_name COLLATE NOCASE ASC"
            };
        }
    }
}
