using System.Collections.Immutable;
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

        public async Task<IReadOnlyList<SeriesFilterItem>> GetAllSeriesAsync(CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string query = @"
                SELECT DISTINCT ser.id, ser.name
                FROM series ser
                WHERE EXISTS (
                    SELECT 1 FROM seasons s
                    JOIN entries ent ON ent.season_id = s.id
                    JOIN entry_drivers ed ON ed.entry_id = ent.id
                    WHERE s.series_id = ser.id
                )
                AND ser.name IS NOT NULL AND ser.name != ''
                ORDER BY ser.name ASC";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<SeriesFilterItem>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new SeriesFilterItem(reader.GetInt32(0), reader.GetString(1)));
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

        public async Task<int?> GetMostRecentYearAsync(CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string query = @"SELECT MAX(year) FROM seasons";

            await using var command = new SqliteCommand(query, connection);
            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? null : Convert.ToInt32(result);
        }

        public async Task<IReadOnlyList<DriverListItem>> GetDriversAsync(DriverIndexQuery query, CancellationToken ct = default)
        {
            var result = await GetDriversPagedAsync(query, ct).ConfigureAwait(false);
            return result.Drivers;
        }

        public async Task<DriverIndexResult> GetDriversPagedAsync(DriverIndexQuery query, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // Pre-compute max year once if needed for ActiveInLastNYears filter
            int? maxYear = query.ActiveInLastNYears.HasValue
                ? await GetMaxYearFromConnectionAsync(connection, ct).ConfigureAwait(false)
                : null;

            // Run count and data queries in parallel for better performance
            var countTask = GetTotalCountAsync(connection, query, maxYear, ct);
            var dataTask = GetDriverDataAsync(connection, query, maxYear, ct);

            await Task.WhenAll(countTask, dataTask).ConfigureAwait(false);

            return new DriverIndexResult(await dataTask, await countTask);
        }

        private static async Task<int?> GetMaxYearFromConnectionAsync(SqliteConnection connection, CancellationToken ct)
        {
            await using var command = new SqliteCommand("SELECT MAX(year) FROM seasons", connection);
            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? null : Convert.ToInt32(result);
        }

        private async Task<int> GetTotalCountAsync(SqliteConnection connection, DriverIndexQuery query, int? maxYear, CancellationToken ct)
        {
            var (sql, parameters) = BuildCountQuery(query, maxYear);

            await using var command = new SqliteCommand(sql, connection);
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? 0 : Convert.ToInt32(result);
        }

        private async Task<IReadOnlyList<DriverListItem>> GetDriverDataAsync(SqliteConnection connection, DriverIndexQuery query, int? maxYear, CancellationToken ct)
        {
            var (sql, parameters) = BuildDataQuery(query, maxYear);

            await using var command = new SqliteCommand(sql, connection);
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<DriverListItem>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new DriverListItem(
                    PageId: reader.IsDBNull(0) ? null : reader.GetInt64(0),
                    FirstName: reader.IsDBNull(1) ? null : reader.GetString(1),
                    LastName: reader.IsDBNull(2) ? null : reader.GetString(2),
                    DriverName: reader.IsDBNull(3) ? "Unknown Driver" : reader.GetString(3),
                    Nationality: reader.IsDBNull(4) ? null : reader.GetString(4),
                    BirthDate: reader.IsDBNull(5) ? null : reader.GetString(5),
                    PhotoUrl: reader.IsDBNull(6) ? null : reader.GetString(6),
                    CarNumber: reader.IsDBNull(7) ? null : reader.GetString(7),
                    CurrentTeamName: reader.IsDBNull(8) ? null : reader.GetString(8),
                    CurrentTeamId: reader.IsDBNull(9) ? null : reader.GetInt32(9),
                    CurrentSeriesName: reader.IsDBNull(10) ? null : reader.GetString(10),
                    CurrentSeriesId: reader.IsDBNull(11) ? null : reader.GetInt32(11),
                    LastSeenYear: reader.IsDBNull(12) ? null : reader.GetInt32(12),
                    CurrentSeasonWins: reader.IsDBNull(13) ? 0 : reader.GetInt32(13),
                    CurrentSeasonPodiums: reader.IsDBNull(14) ? 0 : reader.GetInt32(14),
                    CurrentSeasonStarts: reader.IsDBNull(15) ? 0 : reader.GetInt32(15)));
            }

            return builder.ToImmutable();
        }

        private (string Sql, List<(string Name, object Value)> Parameters) BuildCountQuery(DriverIndexQuery query, int? maxYear)
        {
            var parameters = new List<(string Name, object Value)>();
            var sql = new StringBuilder();

            sql.AppendLine("SELECT COUNT(*) FROM drivers d WHERE 1=1");
            sql.AppendLine("AND (d.first_name IS NOT NULL OR d.last_name IS NOT NULL OR d.full_name IS NOT NULL)");

            // Search filter
            if (!string.IsNullOrWhiteSpace(query.SearchTerm))
            {
                sql.AppendLine(@"AND (
                    d.full_name LIKE @searchTerm COLLATE NOCASE
                    OR d.first_name LIKE @searchTerm COLLATE NOCASE
                    OR d.last_name LIKE @searchTerm COLLATE NOCASE
                    OR d.title LIKE @searchTerm COLLATE NOCASE
                )");
                parameters.Add(("@searchTerm", $"%{query.SearchTerm}%"));
            }

            // Nationality filter
            if (!string.IsNullOrWhiteSpace(query.NationalityFilter))
            {
                sql.AppendLine("AND d.nationality = @nationality");
                parameters.Add(("@nationality", query.NationalityFilter));
            }

            // Active in last N years filter
            if (query.ActiveInLastNYears.HasValue && maxYear.HasValue)
            {
                sql.AppendLine(@"AND EXISTS (
                    SELECT 1 FROM entry_drivers ed
                    JOIN entries ent ON ed.entry_id = ent.id
                    JOIN seasons s ON ent.season_id = s.id
                    WHERE (ed.driver_id = d.id OR ed.driver_pageid = d.pageid)
                    AND s.year >= @minYear
                )");
                parameters.Add(("@minYear", maxYear.Value - query.ActiveInLastNYears.Value + 1));
            }

            // Series filter (requires subquery)
            if (query.SeriesFilter.HasValue)
            {
                sql.AppendLine(@"AND EXISTS (
                    SELECT 1 FROM entry_drivers ed
                    JOIN entries ent ON ed.entry_id = ent.id
                    JOIN seasons s ON ent.season_id = s.id
                    WHERE (ed.driver_id = d.id OR ed.driver_pageid = d.pageid)
                    AND s.series_id = @seriesFilter
                    AND s.year = (
                        SELECT MAX(s2.year) FROM entry_drivers ed2
                        JOIN entries ent2 ON ed2.entry_id = ent2.id
                        JOIN seasons s2 ON ent2.season_id = s2.id
                        WHERE (ed2.driver_id = d.id OR ed2.driver_pageid = d.pageid)
                    )
                )");
                parameters.Add(("@seriesFilter", query.SeriesFilter.Value));
            }
            else if (query.SeriesFilterNone)
            {
                sql.AppendLine(@"AND NOT EXISTS (
                    SELECT 1 FROM entry_drivers ed
                    JOIN entries ent ON ed.entry_id = ent.id
                    WHERE (ed.driver_id = d.id OR ed.driver_pageid = d.pageid)
                )");
            }

            return (sql.ToString(), parameters);
        }

        private (string Sql, List<(string Name, object Value)> Parameters) BuildDataQuery(DriverIndexQuery query, int? maxYear)
        {
            var parameters = new List<(string Name, object Value)>();
            var sql = new StringBuilder();

            // Optimized query: compute aggregates only for the page we need
            sql.AppendLine(@"
WITH filtered_drivers AS (
    SELECT d.id, d.pageid, d.first_name, d.last_name, d.full_name, d.title,
           d.nationality, d.birth_date, d.photo_url, d.car_number
    FROM drivers d
    WHERE (d.first_name IS NOT NULL OR d.last_name IS NOT NULL OR d.full_name IS NOT NULL)");

            // Search filter
            if (!string.IsNullOrWhiteSpace(query.SearchTerm))
            {
                sql.AppendLine(@"    AND (
                    d.full_name LIKE @searchTerm COLLATE NOCASE
                    OR d.first_name LIKE @searchTerm COLLATE NOCASE
                    OR d.last_name LIKE @searchTerm COLLATE NOCASE
                    OR d.title LIKE @searchTerm COLLATE NOCASE
                )");
                parameters.Add(("@searchTerm", $"%{query.SearchTerm}%"));
            }

            // Nationality filter
            if (!string.IsNullOrWhiteSpace(query.NationalityFilter))
            {
                sql.AppendLine("    AND d.nationality = @nationality");
                parameters.Add(("@nationality", query.NationalityFilter));
            }

            // Active in last N years filter
            if (query.ActiveInLastNYears.HasValue && maxYear.HasValue)
            {
                sql.AppendLine(@"    AND EXISTS (
                        SELECT 1 FROM entry_drivers ed
                        JOIN entries ent ON ed.entry_id = ent.id
                        JOIN seasons s ON ent.season_id = s.id
                        WHERE (ed.driver_id = d.id OR ed.driver_pageid = d.pageid)
                        AND s.year >= @minYear
                    )");
                parameters.Add(("@minYear", maxYear.Value - query.ActiveInLastNYears.Value + 1));
            }

            sql.AppendLine("),");

            // Last seen year - simplified
            sql.AppendLine(@"
last_seen AS (
    SELECT
        COALESCE(ed.driver_id, d.id) AS driver_id,
        MAX(s.year) AS last_seen_year
    FROM entry_drivers ed
    JOIN entries ent ON ed.entry_id = ent.id
    JOIN seasons s ON ent.season_id = s.id
    LEFT JOIN drivers d ON ed.driver_pageid = d.pageid AND ed.driver_id IS NULL
    WHERE COALESCE(ed.driver_id, d.id) IN (SELECT id FROM filtered_drivers)
    GROUP BY COALESCE(ed.driver_id, d.id)
),");

            // Current team and series - simplified, no results join
            sql.AppendLine(@"
current_entry AS (
    SELECT
        COALESCE(ed.driver_id, d.id) AS driver_id,
        COALESCE(tm.id, ent.team_id) AS team_id,
        COALESCE(tm.name, ent.team_name, ent.team_norm) AS team_name,
        ser.id AS series_id,
        ser.name AS series_name,
        s.year,
        ROW_NUMBER() OVER (
            PARTITION BY COALESCE(ed.driver_id, d.id)
            ORDER BY s.year DESC, ent.id DESC
        ) AS rn
    FROM entry_drivers ed
    JOIN entries ent ON ed.entry_id = ent.id
    JOIN seasons s ON ent.season_id = s.id
    JOIN series ser ON s.series_id = ser.id
    LEFT JOIN teams tm ON ent.team_id = tm.id
    LEFT JOIN drivers d ON ed.driver_pageid = d.pageid AND ed.driver_id IS NULL
    WHERE COALESCE(ed.driver_id, d.id) IN (SELECT id FROM filtered_drivers)
)");

            // Season stats - only if needed
            if (query.SeasonId.HasValue)
            {
                sql.AppendLine(@",
season_stats AS (
    SELECT
        COALESCE(res.driver_id, d.id) AS driver_id,
        COUNT(*) AS starts,
        SUM(CASE WHEN res.position = '1' THEN 1 ELSE 0 END) AS wins,
        SUM(CASE WHEN res.position IN ('1', '2', '3') THEN 1 ELSE 0 END) AS podiums
    FROM results res
    JOIN races r ON res.race_id = r.id
    LEFT JOIN drivers d ON res.driver_pageid = d.pageid AND res.driver_id IS NULL
    WHERE r.season_id = @seasonId
    AND COALESCE(res.driver_id, d.id) IN (SELECT id FROM filtered_drivers)
    GROUP BY COALESCE(res.driver_id, d.id)
)");
                parameters.Add(("@seasonId", query.SeasonId.Value));
            }

            // Main select
            sql.AppendLine(@"
SELECT
    fd.pageid,
    fd.first_name,
    fd.last_name,
    COALESCE(fd.full_name,
        CASE
            WHEN fd.first_name IS NOT NULL AND fd.last_name IS NOT NULL THEN fd.first_name || ' ' || fd.last_name
            WHEN fd.first_name IS NOT NULL THEN fd.first_name
            WHEN fd.last_name IS NOT NULL THEN fd.last_name
            ELSE fd.title
        END) AS driver_name,
    fd.nationality,
    fd.birth_date,
    fd.photo_url,
    fd.car_number,
    ce.team_name,
    ce.team_id,
    ce.series_name,
    ce.series_id,
    ls.last_seen_year,");

            if (query.SeasonId.HasValue)
            {
                sql.AppendLine(@"    COALESCE(ss.wins, 0) AS wins,
    COALESCE(ss.podiums, 0) AS podiums,
    COALESCE(ss.starts, 0) AS starts");
            }
            else
            {
                sql.AppendLine(@"    0 AS wins,
    0 AS podiums,
    0 AS starts");
            }

            sql.AppendLine(@"
FROM filtered_drivers fd
LEFT JOIN last_seen ls ON ls.driver_id = fd.id
LEFT JOIN current_entry ce ON ce.driver_id = fd.id AND ce.rn = 1");

            if (query.SeasonId.HasValue)
            {
                sql.AppendLine("LEFT JOIN season_stats ss ON ss.driver_id = fd.id");
            }

            // Series filter in WHERE
            if (query.SeriesFilter.HasValue)
            {
                sql.AppendLine("WHERE ce.series_id = @seriesFilter");
                parameters.Add(("@seriesFilter", query.SeriesFilter.Value));
            }
            else if (query.SeriesFilterNone)
            {
                sql.AppendLine("WHERE ce.series_id IS NULL");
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

        private static string GetOrderByClause(DriverSortOption sortOption)
        {
            return sortOption switch
            {
                DriverSortOption.NameAsc => "ORDER BY last_name COLLATE NOCASE ASC, first_name COLLATE NOCASE ASC",
                DriverSortOption.NameDesc => "ORDER BY last_name COLLATE NOCASE DESC, first_name COLLATE NOCASE DESC",
                DriverSortOption.FirstNameAsc => "ORDER BY first_name COLLATE NOCASE ASC, last_name COLLATE NOCASE ASC",
                DriverSortOption.FirstNameDesc => "ORDER BY first_name COLLATE NOCASE DESC, last_name COLLATE NOCASE DESC",
                DriverSortOption.LastNameAsc => "ORDER BY last_name COLLATE NOCASE ASC, first_name COLLATE NOCASE ASC",
                DriverSortOption.LastNameDesc => "ORDER BY last_name COLLATE NOCASE DESC, first_name COLLATE NOCASE DESC",
                DriverSortOption.MostRecentlyActive => "ORDER BY last_seen_year DESC NULLS LAST, last_name COLLATE NOCASE ASC",
                DriverSortOption.WinsDesc => "ORDER BY wins DESC, last_name COLLATE NOCASE ASC",
                DriverSortOption.PodiumsDesc => "ORDER BY podiums DESC, last_name COLLATE NOCASE ASC",
                DriverSortOption.AgeAsc => "ORDER BY birth_date DESC NULLS LAST, last_name COLLATE NOCASE ASC",
                DriverSortOption.AgeDesc => "ORDER BY birth_date ASC NULLS LAST, last_name COLLATE NOCASE ASC",
                DriverSortOption.CurrentSeries => "ORDER BY series_name COLLATE NOCASE ASC NULLS LAST, last_name COLLATE NOCASE ASC",
                DriverSortOption.CurrentTeam => "ORDER BY team_name COLLATE NOCASE ASC NULLS LAST, last_name COLLATE NOCASE ASC",
                DriverSortOption.Nationality => "ORDER BY nationality COLLATE NOCASE ASC NULLS LAST, last_name COLLATE NOCASE ASC",
                _ => "ORDER BY last_name COLLATE NOCASE ASC, first_name COLLATE NOCASE ASC"
            };
        }
    }
}
