using System.Collections.Immutable;
using System.Security.Cryptography;
using GrandPrixTycoon.Application.Drivers;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Drivers
{
    public sealed class SqliteDriverProfileService : IDriverProfileService
    {
        private readonly string _databasePath;

        public SqliteDriverProfileService(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
        }

        public async Task<DriverProfileHeader?> GetDriverHeaderAsync(Guid driverId, int? seasonId = null, CancellationToken ct = default)
        {
            // Convert GUID back to pageId by finding the matching driver
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // Find driver by testing GUID generation from pageid
            var pageIdResult = await FindPageIdByGuidAsync(connection, driverId, ct).ConfigureAwait(false);
            if (!pageIdResult.HasValue)
                return null;

            return await GetDriverHeaderByPageIdInternalAsync(connection, pageIdResult.Value, seasonId, ct).ConfigureAwait(false);
        }

        public async Task<DriverProfileHeader?> GetDriverHeaderByPageIdAsync(int pageId, int? seasonId = null, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            return await GetDriverHeaderByPageIdInternalAsync(connection, pageId, seasonId, ct).ConfigureAwait(false);
        }

        private async Task<DriverProfileHeader?> GetDriverHeaderByPageIdInternalAsync(
            SqliteConnection connection, int pageId, int? seasonId, CancellationToken ct)
        {
            var query = @"
                SELECT
                    d.id,
                    d.pageid,
                    COALESCE(d.full_name,
                        CASE
                            WHEN d.first_name IS NOT NULL AND d.last_name IS NOT NULL THEN d.first_name || ' ' || d.last_name
                            WHEN d.first_name IS NOT NULL THEN d.first_name
                            WHEN d.last_name IS NOT NULL THEN d.last_name
                            ELSE d.title
                        END) AS driver_name,
                    d.first_name,
                    d.last_name,
                    d.nationality,
                    d.birth_date,
                    d.photo_url,
                    d.car_number,
                    bt.team_name,
                    bt.team_id,
                    bt.season_id
                FROM drivers d
                LEFT JOIN (
                    SELECT
                        COALESCE(ed.driver_id, (SELECT id FROM drivers WHERE pageid = ed.driver_pageid LIMIT 1)) AS driver_db_id,
                        ed.driver_pageid,
                        COALESCE(tm.id, ent.team_id) AS team_id,
                        COALESCE(tm.name, ent.team_name, ent.team_norm) AS team_name,
                        ent.season_id,
                        COUNT(DISTINCT res.race_id) AS race_count,
                        ROW_NUMBER() OVER (
                            PARTITION BY COALESCE(ed.driver_id, (SELECT id FROM drivers WHERE pageid = ed.driver_pageid LIMIT 1)), ed.driver_pageid
                            ORDER BY COUNT(DISTINCT res.race_id) DESC, COALESCE(tm.name, ent.team_name, ent.team_norm) ASC
                        ) AS rn
                    FROM entry_drivers ed
                    JOIN entries ent ON ed.entry_id = ent.id
                    LEFT JOIN teams tm ON ent.team_id = tm.id
                    LEFT JOIN results res ON res.entry_driver_id = ed.id" +
                    (seasonId.HasValue ? " WHERE ent.season_id = @seasonId" : "") + @"
                    GROUP BY COALESCE(ed.driver_id, (SELECT id FROM drivers WHERE pageid = ed.driver_pageid LIMIT 1)), ed.driver_pageid, COALESCE(tm.id, ent.team_id), COALESCE(tm.name, ent.team_name, ent.team_norm), ent.season_id
                ) bt ON (bt.driver_db_id = d.id OR (bt.driver_db_id IS NULL AND bt.driver_pageid = d.pageid)) AND bt.rn = 1
                WHERE d.pageid = @pageId";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@pageId", pageId);
            if (seasonId.HasValue)
            {
                command.Parameters.AddWithValue("@seasonId", seasonId.Value);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                return null;

            var dbPageId = reader.IsDBNull(1) ? (int?)null : reader.GetInt32(1);

            return new DriverProfileHeader(
                DriverId: dbPageId.HasValue ? GenerateGuidFromPageId(dbPageId.Value) : null,
                DatabaseId: reader.IsDBNull(0) ? null : reader.GetInt32(0),
                PageId: dbPageId,
                DriverName: reader.IsDBNull(2) ? "Unknown Driver" : reader.GetString(2),
                FirstName: reader.IsDBNull(3) ? null : reader.GetString(3),
                LastName: reader.IsDBNull(4) ? null : reader.GetString(4),
                Nationality: reader.IsDBNull(5) ? null : reader.GetString(5),
                BirthDate: reader.IsDBNull(6) ? null : reader.GetString(6),
                PhotoUrl: reader.IsDBNull(7) ? null : reader.GetString(7),
                CarNumber: reader.IsDBNull(8) ? null : reader.GetString(8),
                CurrentTeamName: reader.IsDBNull(9) ? null : reader.GetString(9),
                CurrentTeamId: reader.IsDBNull(10) ? null : reader.GetInt32(10),
                CurrentSeasonId: reader.IsDBNull(11) ? null : reader.GetInt32(11));
        }

        public async Task<DriverSeasonSummary?> GetSeasonSummaryAsync(Guid driverId, int seasonId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var pageId = await FindPageIdByGuidAsync(connection, driverId, ct).ConfigureAwait(false);
            if (!pageId.HasValue)
                return null;

            const string query = @"
                WITH driver_results AS (
                    SELECT
                        res.position,
                        res.is_pole_position,
                        res.is_fastest_lap
                    FROM results res
                    JOIN races r ON res.race_id = r.id
                    JOIN drivers d ON (res.driver_id = d.id OR res.driver_pageid = d.pageid)
                    WHERE r.season_id = @seasonId AND d.pageid = @pageId
                ),
                season_info AS (
                    SELECT s.id, s.year, se.id AS series_id, se.name AS series_name
                    FROM seasons s
                    JOIN series se ON s.series_id = se.id
                    WHERE s.id = @seasonId
                ),
                points_info AS (
                    SELECT COALESCE(SUM(ed.points), 0) AS total_points
                    FROM entry_drivers ed
                    JOIN entries ent ON ed.entry_id = ent.id
                    JOIN drivers d ON (ed.driver_id = d.id OR ed.driver_pageid = d.pageid)
                    WHERE ent.season_id = @seasonId AND d.pageid = @pageId
                )
                SELECT
                    si.id,
                    si.year,
                    si.series_id,
                    si.series_name,
                    (SELECT COUNT(*) FROM driver_results) AS starts,
                    (SELECT COUNT(*) FROM driver_results WHERE position = '1') AS wins,
                    (SELECT COUNT(*) FROM driver_results WHERE position IN ('1', '2', '3')) AS podiums,
                    (SELECT COUNT(*) FROM driver_results WHERE is_pole_position = 1) AS poles,
                    (SELECT COUNT(*) FROM driver_results WHERE is_fastest_lap = 1) AS fastest_laps,
                    (SELECT COUNT(*) FROM driver_results WHERE position GLOB '[0-9]*') AS finishes,
                    (SELECT COUNT(*) FROM driver_results WHERE position NOT GLOB '[0-9]*') AS non_classified,
                    pi.total_points
                FROM season_info si, points_info pi";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);
            command.Parameters.AddWithValue("@pageId", pageId.Value);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                return null;

            if (reader.IsDBNull(0))
                return null;

            return new DriverSeasonSummary(
                SeasonId: reader.GetInt32(0),
                Year: reader.GetInt32(1),
                SeriesId: reader.GetInt32(2),
                SeriesName: reader.IsDBNull(3) ? "Unknown Series" : reader.GetString(3),
                Starts: reader.GetInt32(4),
                Wins: reader.GetInt32(5),
                Podiums: reader.GetInt32(6),
                Poles: reader.GetInt32(7),
                FastestLaps: reader.GetInt32(8),
                Finishes: reader.GetInt32(9),
                NonClassified: reader.GetInt32(10),
                Points: reader.IsDBNull(11) ? 0m : reader.GetDecimal(11));
        }

        public async Task<int?> GetMostRecentSeasonWithResultsAsync(Guid driverId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var pageId = await FindPageIdByGuidAsync(connection, driverId, ct).ConfigureAwait(false);
            if (!pageId.HasValue)
                return null;

            const string query = @"
                SELECT s.id
                FROM results res
                JOIN races r ON res.race_id = r.id
                JOIN seasons s ON r.season_id = s.id
                JOIN drivers d ON (res.driver_id = d.id OR res.driver_pageid = d.pageid)
                WHERE d.pageid = @pageId
                ORDER BY s.year DESC
                LIMIT 1";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@pageId", pageId.Value);

            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? null : Convert.ToInt32(result);
        }

        public async Task<IReadOnlyList<DriverFormRow>> GetFormAsync(Guid driverId, int seasonId, int count = 5, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var pageId = await FindPageIdByGuidAsync(connection, driverId, ct).ConfigureAwait(false);
            if (!pageId.HasValue)
                return ImmutableList<DriverFormRow>.Empty;

            const string query = @"
                SELECT
                    r.id AS race_id,
                    r.race_name,
                    r.race_order AS round,
                    res.position,
                    COALESCE(tm.id, ent.team_id) AS team_id,
                    COALESCE(tm.name, ent.team_name, ent.team_norm) AS team_name
                FROM results res
                JOIN races r ON res.race_id = r.id
                JOIN drivers d ON (res.driver_id = d.id OR res.driver_pageid = d.pageid)
                LEFT JOIN entry_drivers ed ON res.entry_driver_id = ed.id
                LEFT JOIN entries ent ON ed.entry_id = ent.id
                LEFT JOIN teams tm ON ent.team_id = tm.id
                WHERE r.season_id = @seasonId AND d.pageid = @pageId
                ORDER BY r.race_order DESC
                LIMIT @count";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);
            command.Parameters.AddWithValue("@pageId", pageId.Value);
            command.Parameters.AddWithValue("@count", count);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<DriverFormRow>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new DriverFormRow(
                    RaceId: reader.GetInt32(0),
                    RaceName: reader.IsDBNull(1) ? "Unknown Race" : reader.GetString(1),
                    Round: reader.GetInt32(2),
                    PositionText: reader.IsDBNull(3) ? "—" : reader.GetString(3),
                    TeamId: reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    TeamName: reader.IsDBNull(5) ? null : reader.GetString(5)));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<DriverResultRow>> GetResultsAsync(DriverResultsQuery query, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var pageId = await FindPageIdByGuidAsync(connection, query.DriverId, ct).ConfigureAwait(false);
            if (!pageId.HasValue)
                return ImmutableList<DriverResultRow>.Empty;

            var sql = @"
                SELECT
                    res.id AS result_id,
                    r.id AS race_id,
                    r.race_name,
                    r.race_order AS round,
                    s.id AS season_id,
                    s.year,
                    se.id AS series_id,
                    se.name AS series_name,
                    COALESCE(tm.id, ent.team_id) AS team_id,
                    COALESCE(tm.name, ent.team_name, ent.team_norm) AS team_name,
                    res.position,
                    res.is_pole_position,
                    res.is_fastest_lap,
                    res.status
                FROM results res
                JOIN races r ON res.race_id = r.id
                JOIN seasons s ON r.season_id = s.id
                JOIN series se ON s.series_id = se.id
                JOIN drivers d ON (res.driver_id = d.id OR res.driver_pageid = d.pageid)
                LEFT JOIN entry_drivers ed ON res.entry_driver_id = ed.id
                LEFT JOIN entries ent ON ed.entry_id = ent.id
                LEFT JOIN teams tm ON ent.team_id = tm.id
                WHERE d.pageid = @pageId";

            if (query.SeasonId.HasValue)
            {
                sql += " AND s.id = @seasonId";
            }

            if (query.Filter == ResultFilter.ClassifiedOnly)
            {
                sql += " AND res.position GLOB '[0-9]*'";
            }
            else if (query.Filter == ResultFilter.NonClassifiedOnly)
            {
                sql += " AND res.position NOT GLOB '[0-9]*'";
            }

            sql += " ORDER BY s.year DESC, r.race_order ASC";

            await using var command = new SqliteCommand(sql, connection);
            command.Parameters.AddWithValue("@pageId", pageId.Value);
            if (query.SeasonId.HasValue)
            {
                command.Parameters.AddWithValue("@seasonId", query.SeasonId.Value);
            }

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<DriverResultRow>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var positionText = reader.IsDBNull(10) ? "—" : reader.GetString(10);
                var positionNum = ParsePositionNum(positionText);

                builder.Add(new DriverResultRow(
                    ResultId: reader.GetInt32(0),
                    RaceId: reader.GetInt32(1),
                    RaceName: reader.IsDBNull(2) ? "Unknown Race" : reader.GetString(2),
                    Round: reader.GetInt32(3),
                    SeasonId: reader.GetInt32(4),
                    Year: reader.GetInt32(5),
                    SeriesId: reader.GetInt32(6),
                    SeriesName: reader.IsDBNull(7) ? "Unknown Series" : reader.GetString(7),
                    TeamId: reader.IsDBNull(8) ? null : reader.GetInt32(8),
                    TeamName: reader.IsDBNull(9) ? null : reader.GetString(9),
                    PositionText: positionText,
                    PositionNum: positionNum,
                    IsPolePosition: !reader.IsDBNull(11) && reader.GetBoolean(11),
                    IsFastestLap: !reader.IsDBNull(12) && reader.GetBoolean(12),
                    Status: reader.IsDBNull(13) ? null : reader.GetString(13)));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<SeasonOption>> GetSeasonsWithResultsAsync(Guid driverId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var pageId = await FindPageIdByGuidAsync(connection, driverId, ct).ConfigureAwait(false);
            if (!pageId.HasValue)
                return ImmutableList<SeasonOption>.Empty;

            const string query = @"
                SELECT DISTINCT
                    s.id,
                    s.year,
                    se.name
                FROM results res
                JOIN races r ON res.race_id = r.id
                JOIN seasons s ON r.season_id = s.id
                JOIN series se ON s.series_id = se.id
                JOIN drivers d ON (res.driver_id = d.id OR res.driver_pageid = d.pageid)
                WHERE d.pageid = @pageId
                ORDER BY s.year DESC, se.name ASC";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@pageId", pageId.Value);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<SeasonOption>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                builder.Add(new SeasonOption(
                    SeasonId: reader.GetInt32(0),
                    Year: reader.GetInt32(1),
                    SeriesName: reader.IsDBNull(2) ? "Unknown Series" : reader.GetString(2)));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<DriverSeasonEntry>> GetSeasonParticipationAsync(Guid driverId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var pageId = await FindPageIdByGuidAsync(connection, driverId, ct).ConfigureAwait(false);
            if (!pageId.HasValue)
                return ImmutableList<DriverSeasonEntry>.Empty;

            // First, get all seasons
            const string seasonQuery = @"
                SELECT DISTINCT
                    s.id AS season_id,
                    s.year,
                    se.id AS series_id,
                    se.name AS series_name
                FROM entry_drivers ed
                JOIN entries ent ON ed.entry_id = ent.id
                JOIN seasons s ON ent.season_id = s.id
                JOIN series se ON s.series_id = se.id
                JOIN drivers d ON (ed.driver_id = d.id OR ed.driver_pageid = d.pageid)
                WHERE d.pageid = @pageId
                ORDER BY s.year DESC, se.name ASC";

            await using var seasonCommand = new SqliteCommand(seasonQuery, connection);
            seasonCommand.Parameters.AddWithValue("@pageId", pageId.Value);

            var seasons = new List<(int SeasonId, int Year, int SeriesId, string SeriesName)>();
            await using (var reader = await seasonCommand.ExecuteReaderAsync(ct).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    seasons.Add((
                        reader.GetInt32(0),
                        reader.GetInt32(1),
                        reader.GetInt32(2),
                        reader.IsDBNull(3) ? "Unknown Series" : reader.GetString(3)));
                }
            }

            // Then, get teams for each season
            const string teamQuery = @"
                SELECT DISTINCT
                    ent.season_id,
                    COALESCE(tm.id, ent.team_id) AS team_id,
                    COALESCE(tm.name, ent.team_name, ent.team_norm) AS team_name
                FROM entry_drivers ed
                JOIN entries ent ON ed.entry_id = ent.id
                LEFT JOIN teams tm ON ent.team_id = tm.id
                JOIN drivers d ON (ed.driver_id = d.id OR ed.driver_pageid = d.pageid)
                WHERE d.pageid = @pageId
                ORDER BY ent.season_id, team_name";

            await using var teamCommand = new SqliteCommand(teamQuery, connection);
            teamCommand.Parameters.AddWithValue("@pageId", pageId.Value);

            var teamsBySeason = new Dictionary<int, List<DriverSeasonTeam>>();
            await using (var reader = await teamCommand.ExecuteReaderAsync(ct).ConfigureAwait(false))
            {
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    var seasonId = reader.GetInt32(0);
                    var teamId = reader.IsDBNull(1) ? (int?)null : reader.GetInt32(1);
                    var teamName = reader.IsDBNull(2) ? "Unknown Team" : reader.GetString(2);

                    if (!teamsBySeason.TryGetValue(seasonId, out var list))
                    {
                        list = new List<DriverSeasonTeam>();
                        teamsBySeason[seasonId] = list;
                    }
                    list.Add(new DriverSeasonTeam(teamId, teamName));
                }
            }

            var builder = ImmutableList.CreateBuilder<DriverSeasonEntry>();
            foreach (var season in seasons)
            {
                var teams = teamsBySeason.TryGetValue(season.SeasonId, out var teamList)
                    ? teamList.ToImmutableList()
                    : ImmutableList<DriverSeasonTeam>.Empty;

                builder.Add(new DriverSeasonEntry(
                    SeasonId: season.SeasonId,
                    Year: season.Year,
                    SeriesId: season.SeriesId,
                    SeriesName: season.SeriesName,
                    Teams: teams));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<DriverSearchResult>> SearchDriversAsync(string searchTerm, int maxResults = 20, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string query = @"
                SELECT
                    pageid,
                    COALESCE(full_name,
                        CASE
                            WHEN first_name IS NOT NULL AND last_name IS NOT NULL THEN first_name || ' ' || last_name
                            WHEN first_name IS NOT NULL THEN first_name
                            WHEN last_name IS NOT NULL THEN last_name
                            ELSE title
                        END) AS driver_name,
                    nationality
                FROM drivers
                WHERE (first_name IS NOT NULL OR last_name IS NOT NULL OR full_name IS NOT NULL)
                    AND (
                        full_name LIKE @searchTerm COLLATE NOCASE
                        OR (first_name || ' ' || last_name) LIKE @searchTerm COLLATE NOCASE
                        OR first_name LIKE @searchTerm COLLATE NOCASE
                        OR last_name LIKE @searchTerm COLLATE NOCASE
                        OR title LIKE @searchTerm COLLATE NOCASE
                    )
                ORDER BY driver_name COLLATE NOCASE ASC
                LIMIT @maxResults";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@searchTerm", $"%{searchTerm}%");
            command.Parameters.AddWithValue("@maxResults", maxResults);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<DriverSearchResult>();
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var pageId = reader.IsDBNull(0) ? (int?)null : reader.GetInt32(0);

                builder.Add(new DriverSearchResult(
                    DriverId: pageId.HasValue ? GenerateGuidFromPageId(pageId.Value) : null,
                    DriverName: reader.IsDBNull(1) ? "Unknown Driver" : reader.GetString(1),
                    Nationality: reader.IsDBNull(2) ? null : reader.GetString(2)));
            }

            return builder.ToImmutable();
        }

        private async Task<int?> FindPageIdByGuidAsync(SqliteConnection connection, Guid driverId, CancellationToken ct)
        {
            // Load all pageids and find the one that matches the GUID
            const string query = "SELECT pageid FROM drivers WHERE pageid IS NOT NULL";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var pageId = reader.GetInt32(0);
                if (GenerateGuidFromPageId(pageId) == driverId)
                {
                    return pageId;
                }
            }

            return null;
        }

        private static int? ParsePositionNum(string position)
        {
            if (string.IsNullOrWhiteSpace(position))
                return null;
            return int.TryParse(position, out var num) && num > 0 ? num : null;
        }

        private static Guid GenerateGuidFromPageId(int pageId)
        {
            var bytes = BitConverter.GetBytes(pageId);
            var hash = MD5.HashData(bytes);
            return new Guid(hash);
        }
    }
}
