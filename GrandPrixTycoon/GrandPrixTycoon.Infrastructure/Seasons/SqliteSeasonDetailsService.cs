using System.Collections.Immutable;
using System.Security.Cryptography;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Seasons
{
    public sealed class SqliteSeasonDetailsService : ISeasonDetailsService
    {
        private readonly string _databasePath;

        public SqliteSeasonDetailsService(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
        }

        public async Task<SeasonSummary?> GetSeasonSummaryAsync(int seasonId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string query = @"
                SELECT s.id, s.series_id, se.name, s.year
                FROM seasons s
                JOIN series se ON s.series_id = se.id
                WHERE s.id = @seasonId";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                return null;

            var seriesId = reader.GetInt32(1);
            var seriesName = reader.GetString(2);
            var year = reader.GetInt32(3);

            var (prevId, nextId) = await GetAdjacentSeasonsAsync(connection, seriesId, year, ct).ConfigureAwait(false);

            return new SeasonSummary(seasonId, seriesId, seriesName, year, prevId, nextId);
        }

        private static async Task<(int? PreviousId, int? NextId)> GetAdjacentSeasonsAsync(
            SqliteConnection connection, int seriesId, int year, CancellationToken ct)
        {
            const string prevQuery = @"
                SELECT id FROM seasons
                WHERE series_id = @seriesId AND year < @year
                ORDER BY year DESC
                LIMIT 1";

            const string nextQuery = @"
                SELECT id FROM seasons
                WHERE series_id = @seriesId AND year > @year
                ORDER BY year ASC
                LIMIT 1";

            await using var prevCommand = new SqliteCommand(prevQuery, connection);
            prevCommand.Parameters.AddWithValue("@seriesId", seriesId);
            prevCommand.Parameters.AddWithValue("@year", year);
            var prevResult = await prevCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
            var prevId = prevResult is null or DBNull ? (int?)null : Convert.ToInt32(prevResult);

            await using var nextCommand = new SqliteCommand(nextQuery, connection);
            nextCommand.Parameters.AddWithValue("@seriesId", seriesId);
            nextCommand.Parameters.AddWithValue("@year", year);
            var nextResult = await nextCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
            var nextId = nextResult is null or DBNull ? (int?)null : Convert.ToInt32(nextResult);

            return (prevId, nextId);
        }

        public async Task<IReadOnlyList<CalendarItem>> GetCalendarAsync(int seasonId, CancellationToken ct = default)
        {
            var builder = ImmutableList.CreateBuilder<CalendarItem>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string query = @"
                SELECT r.id, r.race_order, r.race_name, r.track_id, t.full_name, t.country, t.locality
                FROM races r
                LEFT JOIN tracks t ON r.track_id = t.id
                WHERE r.season_id = @seasonId
                ORDER BY r.race_order ASC";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var raceId = reader.GetInt32(0);
                var round = reader.GetInt32(1);
                var raceName = reader.IsDBNull(2) ? "Unknown" : reader.GetString(2);
                var trackId = reader.IsDBNull(3) ? (int?)null : reader.GetInt32(3);
                var trackName = reader.IsDBNull(4) ? null : reader.GetString(4);
                var country = reader.IsDBNull(5) ? null : reader.GetString(5);
                var locality = reader.IsDBNull(6) ? null : reader.GetString(6);

                builder.Add(new CalendarItem(raceId, round, raceName, trackId, trackName, country, locality));
            }

            return builder.ToImmutable();
        }

        public async Task<IReadOnlyList<DriverStandingRow>> GetDriverStandingsAsync(int seasonId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // Get driver standings from entry_drivers (championship points)
            // with additional stats from results table
            const string query = @"
                WITH driver_points AS (
                    SELECT
                        COALESCE(ed.driver_id, ed.driver_pageid) AS driver_key,
                        d.first_name,
                        d.last_name,
                        ed.driver_pageid,
                        ed.driver_title,
                        SUM(COALESCE(ed.points, 0)) AS total_points
                    FROM entry_drivers ed
                    JOIN entries e ON ed.entry_id = e.id
                    LEFT JOIN drivers d ON ed.driver_id = d.id
                    WHERE e.season_id = @seasonId
                    GROUP BY COALESCE(ed.driver_id, ed.driver_pageid, ed.driver_title)
                ),
                driver_results AS (
                    SELECT
                        COALESCE(res.driver_id, res.driver_pageid) AS driver_key,
                        COUNT(CASE WHEN res.position = '1' THEN 1 END) AS wins,
                        COUNT(CASE WHEN res.position IN ('1', '2', '3') THEN 1 END) AS podiums,
                        COUNT(CASE WHEN res.position GLOB '[0-9]*' AND CAST(res.position AS INTEGER) > 0 THEN 1 END) AS finishes,
                        COUNT(CASE WHEN res.position NOT GLOB '[0-9]*' OR CAST(res.position AS INTEGER) <= 0 THEN 1 END) AS non_classified
                    FROM results res
                    JOIN races r ON res.race_id = r.id
                    WHERE r.season_id = @seasonId
                    GROUP BY COALESCE(res.driver_id, res.driver_pageid, res.driver_title)
                )
                SELECT
                    dp.driver_key,
                    dp.first_name,
                    dp.last_name,
                    dp.driver_pageid,
                    dp.driver_title,
                    dp.total_points,
                    COALESCE(dr.wins, 0) AS wins,
                    COALESCE(dr.podiums, 0) AS podiums,
                    COALESCE(dr.finishes, 0) AS finishes,
                    COALESCE(dr.non_classified, 0) AS non_classified
                FROM driver_points dp
                LEFT JOIN driver_results dr ON dp.driver_key = dr.driver_key
                ORDER BY dp.total_points DESC, wins DESC, podiums DESC, finishes DESC";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var results = new List<(Guid? DriverId, string Name, decimal Points, int Wins, int Podiums, int Finishes, int NonClassified)>();

            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var firstName = reader.IsDBNull(1) ? null : reader.GetString(1);
                var lastName = reader.IsDBNull(2) ? null : reader.GetString(2);
                var driverPageId = reader.IsDBNull(3) ? (int?)null : reader.GetInt32(3);
                var driverTitle = reader.IsDBNull(4) ? null : reader.GetString(4);
                var points = reader.IsDBNull(5) ? 0m : Convert.ToDecimal(reader.GetDouble(5));
                var wins = reader.GetInt32(6);
                var podiums = reader.GetInt32(7);
                var finishes = reader.GetInt32(8);
                var nonClassified = reader.GetInt32(9);

                var driverId = driverPageId.HasValue ? GenerateGuidFromPageId(driverPageId.Value) : (Guid?)null;
                var name = BuildDriverName(firstName, lastName) ?? driverTitle ?? "Unknown";

                results.Add((driverId, name, points, wins, podiums, finishes, nonClassified));
            }

            // Sort with tie-breakers (already mostly sorted by SQL, but apply name sort for ties)
            var sorted = results
                .OrderByDescending(r => r.Points)
                .ThenByDescending(r => r.Wins)
                .ThenByDescending(r => r.Podiums)
                .ThenByDescending(r => r.Finishes)
                .ThenBy(r => r.Name)
                .Select((r, i) => new DriverStandingRow(i + 1, r.DriverId, r.Name, r.Points, r.Wins, r.Podiums, r.Finishes, r.NonClassified))
                .ToImmutableList();

            return sorted;
        }

        public async Task<IReadOnlyList<TeamStandingRow>> GetTeamStandingsAsync(int seasonId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // Team standings: sum points from entry_drivers grouped by team
            // Team identity: entries.team_id -> entries.team_norm -> entries.team_name
            const string query = @"
                WITH team_points AS (
                    SELECT
                        COALESCE(e.team_id, e.team_norm, e.team_name) AS team_key,
                        e.team_id,
                        COALESCE(t.name, e.team_name, e.team_norm) AS team_name,
                        SUM(COALESCE(ed.points, 0)) AS total_points
                    FROM entry_drivers ed
                    JOIN entries e ON ed.entry_id = e.id
                    LEFT JOIN teams t ON e.team_id = t.id
                    WHERE e.season_id = @seasonId
                    GROUP BY COALESCE(e.team_id, e.team_norm, e.team_name)
                ),
                team_results AS (
                    SELECT
                        COALESCE(e.team_id, e.team_norm, e.team_name) AS team_key,
                        COUNT(CASE WHEN res.position = '1' THEN 1 END) AS wins,
                        COUNT(CASE WHEN res.position IN ('1', '2', '3') THEN 1 END) AS podiums,
                        COUNT(CASE WHEN res.position GLOB '[0-9]*' AND CAST(res.position AS INTEGER) > 0 THEN 1 END) AS finishes,
                        COUNT(CASE WHEN res.position NOT GLOB '[0-9]*' OR CAST(res.position AS INTEGER) <= 0 THEN 1 END) AS non_classified
                    FROM results res
                    JOIN entry_drivers ed ON res.entry_driver_id = ed.id
                    JOIN entries e ON ed.entry_id = e.id
                    JOIN races r ON res.race_id = r.id
                    WHERE r.season_id = @seasonId
                    GROUP BY COALESCE(e.team_id, e.team_norm, e.team_name)
                )
                SELECT
                    tp.team_id,
                    tp.team_name,
                    tp.total_points,
                    COALESCE(tr.wins, 0) AS wins,
                    COALESCE(tr.podiums, 0) AS podiums,
                    COALESCE(tr.finishes, 0) AS finishes,
                    COALESCE(tr.non_classified, 0) AS non_classified
                FROM team_points tp
                LEFT JOIN team_results tr ON tp.team_key = tr.team_key
                ORDER BY tp.total_points DESC, wins DESC, podiums DESC, finishes DESC";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var results = new List<(int? TeamId, string Name, decimal Points, int Wins, int Podiums, int Finishes, int NonClassified)>();

            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var teamId = reader.IsDBNull(0) ? (int?)null : reader.GetInt32(0);
                var teamName = reader.IsDBNull(1) ? "Unknown" : reader.GetString(1);
                var points = reader.IsDBNull(2) ? 0m : Convert.ToDecimal(reader.GetDouble(2));
                var wins = reader.GetInt32(3);
                var podiums = reader.GetInt32(4);
                var finishes = reader.GetInt32(5);
                var nonClassified = reader.GetInt32(6);

                results.Add((teamId, teamName, points, wins, podiums, finishes, nonClassified));
            }

            // Sort with tie-breakers
            var sorted = results
                .OrderByDescending(r => r.Points)
                .ThenByDescending(r => r.Wins)
                .ThenByDescending(r => r.Podiums)
                .ThenByDescending(r => r.Finishes)
                .ThenBy(r => r.Name)
                .Select((r, i) => new TeamStandingRow(i + 1, r.TeamId, r.Name, r.Points, r.Wins, r.Podiums, r.Finishes, r.NonClassified))
                .ToImmutableList();

            return sorted;
        }

        public async Task<IReadOnlyList<EntryWithDrivers>> GetEntriesAsync(int seasonId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // First, get all entries for the season
            const string entriesQuery = @"
                SELECT e.id, e.car_number, e.team_id, COALESCE(t.name, e.team_name, e.team_norm, 'Unknown') AS team_display
                FROM entries e
                LEFT JOIN teams t ON e.team_id = t.id
                WHERE e.season_id = @seasonId
                ORDER BY e.car_number ASC, team_display ASC";

            var entries = new List<(int Id, string? CarNumber, int? TeamId, string TeamDisplay)>();

            await using (var entryCommand = new SqliteCommand(entriesQuery, connection))
            {
                entryCommand.Parameters.AddWithValue("@seasonId", seasonId);
                await using var entryReader = await entryCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);

                while (await entryReader.ReadAsync(ct).ConfigureAwait(false))
                {
                    var id = entryReader.GetInt32(0);
                    var carNumber = entryReader.IsDBNull(1) ? null : entryReader.GetString(1);
                    var teamId = entryReader.IsDBNull(2) ? (int?)null : entryReader.GetInt32(2);
                    var teamDisplay = entryReader.GetString(3);
                    entries.Add((id, carNumber, teamId, teamDisplay));
                }
            }

            // Now get all entry_drivers for these entries
            const string driversQuery = @"
                SELECT ed.entry_id, ed.driver_pageid, d.first_name, d.last_name, ed.driver_title, ed.position
                FROM entry_drivers ed
                LEFT JOIN drivers d ON ed.driver_id = d.id
                WHERE ed.entry_id IN (SELECT id FROM entries WHERE season_id = @seasonId)
                ORDER BY ed.entry_id, ed.position";

            var driversByEntry = new Dictionary<int, List<EntryDriverInfo>>();

            await using (var driverCommand = new SqliteCommand(driversQuery, connection))
            {
                driverCommand.Parameters.AddWithValue("@seasonId", seasonId);
                await using var driverReader = await driverCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);

                while (await driverReader.ReadAsync(ct).ConfigureAwait(false))
                {
                    var entryId = driverReader.GetInt32(0);
                    var driverPageId = driverReader.IsDBNull(1) ? (int?)null : driverReader.GetInt32(1);
                    var firstName = driverReader.IsDBNull(2) ? null : driverReader.GetString(2);
                    var lastName = driverReader.IsDBNull(3) ? null : driverReader.GetString(3);
                    var driverTitle = driverReader.IsDBNull(4) ? null : driverReader.GetString(4);
                    var position = driverReader.IsDBNull(5) ? null : driverReader.GetString(5);

                    var driverId = driverPageId.HasValue ? GenerateGuidFromPageId(driverPageId.Value) : (Guid?)null;
                    var name = BuildDriverName(firstName, lastName) ?? driverTitle ?? "Unknown";

                    if (!driversByEntry.TryGetValue(entryId, out var list))
                    {
                        list = new List<EntryDriverInfo>();
                        driversByEntry[entryId] = list;
                    }
                    list.Add(new EntryDriverInfo(driverId, name, position));
                }
            }

            // Build the result
            var result = entries
                .Select(e => new EntryWithDrivers(
                    e.Id,
                    e.CarNumber,
                    e.TeamId,
                    e.TeamDisplay,
                    driversByEntry.TryGetValue(e.Id, out var drivers) ? drivers : Array.Empty<EntryDriverInfo>()))
                .ToImmutableList();

            return result;
        }

        private static Guid GenerateGuidFromPageId(int pageId)
        {
            var bytes = BitConverter.GetBytes(pageId);
            var hash = MD5.HashData(bytes);
            return new Guid(hash);
        }

        private static string? BuildDriverName(string? firstName, string? lastName)
        {
            if (string.IsNullOrWhiteSpace(firstName) && string.IsNullOrWhiteSpace(lastName))
                return null;
            if (string.IsNullOrWhiteSpace(firstName))
                return lastName;
            if (string.IsNullOrWhiteSpace(lastName))
                return firstName;
            return $"{firstName} {lastName}";
        }
    }
}
