using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using GrandPrixTycoon.Application.Drivers;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Drivers
{
    public sealed class SqliteDriverIndexService : IDriverIndexService
    {
        private readonly string _databasePath;

        public SqliteDriverIndexService(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
        }

        public async Task<IReadOnlyList<string>> GetAllNationalitiesAsync(CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string query = @"
                SELECT DISTINCT nationality
                FROM drivers
                WHERE nationality IS NOT NULL AND nationality != ''
                ORDER BY nationality ASC";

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

        public async Task<IReadOnlyList<DriverListItem>> GetDriversAsync(DriverIndexQuery query, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // Build the query with CTEs for aggregations
            var sql = new StringBuilder();

            // CTE: last_seen_year - most recent season each driver appeared in
            sql.AppendLine(@"
WITH last_seen AS (
    SELECT
        COALESCE(ed.driver_id, (SELECT id FROM drivers WHERE pageid = ed.driver_pageid LIMIT 1)) AS driver_db_id,
        ed.driver_pageid,
        MAX(s.year) AS last_seen_year
    FROM entry_drivers ed
    JOIN entries ent ON ed.entry_id = ent.id
    JOIN seasons s ON ent.season_id = s.id
    GROUP BY COALESCE(ed.driver_id, (SELECT id FROM drivers WHERE pageid = ed.driver_pageid LIMIT 1)), ed.driver_pageid
),");

            // CTE: season_stats - wins/podiums/starts for selected season
            if (query.SeasonId.HasValue)
            {
                sql.AppendLine(@"
season_stats AS (
    SELECT
        COALESCE(res.driver_id, (SELECT id FROM drivers WHERE pageid = res.driver_pageid LIMIT 1)) AS driver_db_id,
        res.driver_pageid,
        COUNT(*) AS starts,
        SUM(CASE WHEN res.position = '1' THEN 1 ELSE 0 END) AS wins,
        SUM(CASE WHEN res.position IN ('1', '2', '3') THEN 1 ELSE 0 END) AS podiums
    FROM results res
    JOIN races r ON res.race_id = r.id
    WHERE r.season_id = @seasonId
    GROUP BY COALESCE(res.driver_id, (SELECT id FROM drivers WHERE pageid = res.driver_pageid LIMIT 1)), res.driver_pageid
),");
            }
            else
            {
                sql.AppendLine(@"
season_stats AS (
    SELECT NULL AS driver_db_id, NULL AS driver_pageid, 0 AS starts, 0 AS wins, 0 AS podiums WHERE 0
),");
            }

            // CTE: current_team - team for the selected season (most frequent by races or first alphabetically)
            if (query.SeasonId.HasValue)
            {
                sql.AppendLine(@"
current_team AS (
    SELECT
        COALESCE(ed.driver_id, (SELECT id FROM drivers WHERE pageid = ed.driver_pageid LIMIT 1)) AS driver_db_id,
        ed.driver_pageid,
        COALESCE(tm.id, ent.team_id) AS team_id,
        COALESCE(tm.name, ent.team_name, ent.team_norm) AS team_name,
        COUNT(DISTINCT res.race_id) AS race_count
    FROM entry_drivers ed
    JOIN entries ent ON ed.entry_id = ent.id
    LEFT JOIN teams tm ON ent.team_id = tm.id
    LEFT JOIN results res ON res.entry_driver_id = ed.id
    WHERE ent.season_id = @seasonId
    GROUP BY COALESCE(ed.driver_id, (SELECT id FROM drivers WHERE pageid = ed.driver_pageid LIMIT 1)), ed.driver_pageid, COALESCE(tm.id, ent.team_id), COALESCE(tm.name, ent.team_name, ent.team_norm)
),
best_team AS (
    SELECT
        driver_db_id,
        driver_pageid,
        team_id,
        team_name,
        ROW_NUMBER() OVER (
            PARTITION BY driver_db_id, driver_pageid
            ORDER BY race_count DESC, team_name ASC
        ) AS rn
    FROM current_team
),");
            }
            else
            {
                sql.AppendLine(@"
best_team AS (
    SELECT NULL AS driver_db_id, NULL AS driver_pageid, NULL AS team_id, NULL AS team_name, 1 AS rn WHERE 0
),");
            }

            // CTE: active_in_season - drivers active in selected season
            if (query.SeasonId.HasValue && query.ActiveInSeasonOnly)
            {
                sql.AppendLine(@"
active_drivers AS (
    SELECT DISTINCT
        COALESCE(ed.driver_id, (SELECT id FROM drivers WHERE pageid = ed.driver_pageid LIMIT 1)) AS driver_db_id,
        ed.driver_pageid
    FROM entry_drivers ed
    JOIN entries ent ON ed.entry_id = ent.id
    WHERE ent.season_id = @seasonId
),");
            }
            else
            {
                sql.AppendLine(@"
active_drivers AS (
    SELECT NULL AS driver_db_id, NULL AS driver_pageid WHERE 0
),");
            }

            // Main select
            sql.AppendLine(@"
driver_data AS (
    SELECT
        d.id AS db_id,
        d.pageid,
        COALESCE(d.full_name,
            CASE
                WHEN d.first_name IS NOT NULL AND d.last_name IS NOT NULL THEN d.first_name || ' ' || d.last_name
                WHEN d.first_name IS NOT NULL THEN d.first_name
                WHEN d.last_name IS NOT NULL THEN d.last_name
                ELSE d.title
            END) AS driver_name,
        d.nationality,
        d.birth_date,
        d.photo_url,
        d.car_number,
        bt.team_name AS current_team_name,
        bt.team_id AS current_team_id,
        ls.last_seen_year,
        COALESCE(ss.wins, 0) AS season_wins,
        COALESCE(ss.podiums, 0) AS season_podiums,
        COALESCE(ss.starts, 0) AS season_starts
    FROM drivers d
    LEFT JOIN last_seen ls ON ls.driver_db_id = d.id OR (ls.driver_db_id IS NULL AND ls.driver_pageid = d.pageid)
    LEFT JOIN season_stats ss ON ss.driver_db_id = d.id OR (ss.driver_db_id IS NULL AND ss.driver_pageid = d.pageid)
    LEFT JOIN best_team bt ON (bt.driver_db_id = d.id OR (bt.driver_db_id IS NULL AND bt.driver_pageid = d.pageid)) AND bt.rn = 1
    WHERE (d.first_name IS NOT NULL OR d.last_name IS NOT NULL OR d.full_name IS NOT NULL)");

            // Apply search filter
            if (!string.IsNullOrWhiteSpace(query.SearchTerm))
            {
                sql.AppendLine(@"
        AND (
            d.full_name LIKE @searchTerm COLLATE NOCASE
            OR (d.first_name || ' ' || d.last_name) LIKE @searchTerm COLLATE NOCASE
            OR d.first_name LIKE @searchTerm COLLATE NOCASE
            OR d.last_name LIKE @searchTerm COLLATE NOCASE
            OR d.title LIKE @searchTerm COLLATE NOCASE
        )");
            }

            // Apply nationality filter
            if (!string.IsNullOrWhiteSpace(query.NationalityFilter))
            {
                sql.AppendLine("        AND d.nationality = @nationality");
            }

            // Apply active in season filter
            if (query.SeasonId.HasValue && query.ActiveInSeasonOnly)
            {
                sql.AppendLine(@"
        AND EXISTS (SELECT 1 FROM active_drivers ad WHERE ad.driver_db_id = d.id OR (ad.driver_db_id IS NULL AND ad.driver_pageid = d.pageid))");
            }

            sql.AppendLine(")");

            // Final select with ordering
            sql.AppendLine(@"
SELECT
    db_id,
    pageid,
    driver_name,
    nationality,
    birth_date,
    photo_url,
    car_number,
    current_team_name,
    current_team_id,
    last_seen_year,
    season_wins,
    season_podiums,
    season_starts
FROM driver_data");

            // Apply sorting
            sql.AppendLine(GetOrderByClause(query.SortBy, query.CurrentDate));

            await using var command = new SqliteCommand(sql.ToString(), connection);

            if (query.SeasonId.HasValue)
            {
                command.Parameters.AddWithValue("@seasonId", query.SeasonId.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.SearchTerm))
            {
                command.Parameters.AddWithValue("@searchTerm", $"%{query.SearchTerm}%");
            }

            if (!string.IsNullOrWhiteSpace(query.NationalityFilter))
            {
                command.Parameters.AddWithValue("@nationality", query.NationalityFilter);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<DriverListItem>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var pageId = reader.IsDBNull(1) ? (int?)null : reader.GetInt32(1);
                var driverId = pageId.HasValue ? GenerateGuidFromPageId(pageId.Value) : (Guid?)null;

                builder.Add(new DriverListItem(
                    DriverId: driverId,
                    DriverName: reader.IsDBNull(2) ? "Unknown Driver" : reader.GetString(2),
                    Nationality: reader.IsDBNull(3) ? null : reader.GetString(3),
                    BirthDate: reader.IsDBNull(4) ? null : reader.GetString(4),
                    PhotoUrl: reader.IsDBNull(5) ? null : reader.GetString(5),
                    CarNumber: reader.IsDBNull(6) ? null : reader.GetString(6),
                    CurrentTeamName: reader.IsDBNull(7) ? null : reader.GetString(7),
                    CurrentTeamId: reader.IsDBNull(8) ? null : reader.GetInt32(8),
                    LastSeenYear: reader.IsDBNull(9) ? null : reader.GetInt32(9),
                    CurrentSeasonWins: reader.GetInt32(10),
                    CurrentSeasonPodiums: reader.GetInt32(11),
                    CurrentSeasonStarts: reader.GetInt32(12)));
            }

            return builder.ToImmutable();
        }

        private static string GetOrderByClause(DriverSortOption sortOption, DateOnly? currentDate)
        {
            return sortOption switch
            {
                DriverSortOption.NameAsc => "ORDER BY driver_name COLLATE NOCASE ASC",
                DriverSortOption.NameDesc => "ORDER BY driver_name COLLATE NOCASE DESC",
                DriverSortOption.MostRecentlyActive => "ORDER BY last_seen_year DESC NULLS LAST, driver_name COLLATE NOCASE ASC",
                DriverSortOption.WinsDesc => "ORDER BY season_wins DESC, driver_name COLLATE NOCASE ASC",
                DriverSortOption.PodiumsDesc => "ORDER BY season_podiums DESC, driver_name COLLATE NOCASE ASC",
                DriverSortOption.AgeAsc => "ORDER BY birth_date DESC NULLS LAST, driver_name COLLATE NOCASE ASC",
                DriverSortOption.AgeDesc => "ORDER BY birth_date ASC NULLS LAST, driver_name COLLATE NOCASE ASC",
                DriverSortOption.CurrentSeries => "ORDER BY current_team_name COLLATE NOCASE ASC NULLS LAST, driver_name COLLATE NOCASE ASC",
                _ => "ORDER BY driver_name COLLATE NOCASE ASC"
            };
        }

        private static Guid GenerateGuidFromPageId(int pageId)
        {
            var bytes = BitConverter.GetBytes(pageId);
            var hash = MD5.HashData(bytes);
            return new Guid(hash);
        }
    }
}
