using System.Collections.Immutable;
using System.Security.Cryptography;
using GrandPrixTycoon.Application.Races;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Races
{
    public sealed class SqliteRaceDetailsService : IRaceDetailsService
    {
        private readonly string _databasePath;

        public SqliteRaceDetailsService(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
        }

        public async Task<RaceHeader?> GetRaceHeaderAsync(int raceId, CancellationToken ct = default)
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
                    r.id,
                    r.race_name,
                    r.race_order,
                    s.id AS season_id,
                    s.year,
                    se.id AS series_id,
                    se.name AS series_name,
                    t.id AS track_id,
                    t.full_name AS track_name,
                    t.country AS track_country,
                    t.locality AS track_locality
                FROM races r
                JOIN seasons s ON r.season_id = s.id
                JOIN series se ON s.series_id = se.id
                LEFT JOIN tracks t ON r.track_id = t.id
                WHERE r.id = @raceId";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@raceId", raceId);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                return null;

            return new RaceHeader(
                RaceId: reader.GetInt32(0),
                RaceName: reader.IsDBNull(1) ? "Unknown Race" : reader.GetString(1),
                Round: reader.GetInt32(2),
                SeasonId: reader.GetInt32(3),
                Year: reader.GetInt32(4),
                SeriesId: reader.GetInt32(5),
                SeriesName: reader.IsDBNull(6) ? "Unknown Series" : reader.GetString(6),
                TrackId: reader.IsDBNull(7) ? null : reader.GetInt32(7),
                TrackName: reader.IsDBNull(8) ? null : reader.GetString(8),
                TrackCountry: reader.IsDBNull(9) ? null : reader.GetString(9),
                TrackLocality: reader.IsDBNull(10) ? null : reader.GetString(10));
        }

        public async Task<IReadOnlyList<ClassificationRow>> GetClassificationAsync(int raceId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // Classification query with full resolution:
            // - Driver: drivers table via results.driver_id, fallback to driver_title
            // - Team: through entry_driver_id -> entry_drivers -> entries -> teams
            // - Car number: from entries via entry_driver_id
            const string query = @"
                SELECT
                    res.id AS result_id,
                    res.position,
                    res.driver_pageid,
                    d.first_name,
                    d.last_name,
                    res.driver_title,
                    COALESCE(tm.id, ent.team_id) AS team_id,
                    COALESCE(tm.name, ent.team_name, ent.team_norm) AS team_name,
                    ent.car_number,
                    res.is_pole_position,
                    res.is_fastest_lap,
                    res.status
                FROM results res
                LEFT JOIN drivers d ON res.driver_id = d.id
                LEFT JOIN entry_drivers ed ON res.entry_driver_id = ed.id
                LEFT JOIN entries ent ON ed.entry_id = ent.id
                LEFT JOIN teams tm ON ent.team_id = tm.id
                WHERE res.race_id = @raceId
                ORDER BY
                    CASE WHEN res.position GLOB '[0-9]*' THEN CAST(res.position AS INTEGER) ELSE 9999 END ASC,
                    res.position ASC";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@raceId", raceId);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            var builder = ImmutableList.CreateBuilder<ClassificationRow>();

            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var resultId = reader.GetInt32(0);
                var position = reader.IsDBNull(1) ? "—" : reader.GetString(1);
                var driverPageId = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2);
                var firstName = reader.IsDBNull(3) ? null : reader.GetString(3);
                var lastName = reader.IsDBNull(4) ? null : reader.GetString(4);
                var driverTitle = reader.IsDBNull(5) ? null : reader.GetString(5);
                var teamId = reader.IsDBNull(6) ? (int?)null : reader.GetInt32(6);
                var teamName = reader.IsDBNull(7) ? "—" : reader.GetString(7);
                var carNumber = reader.IsDBNull(8) ? null : reader.GetString(8);
                var isPolePosition = !reader.IsDBNull(9) && reader.GetBoolean(9);
                var isFastestLap = !reader.IsDBNull(10) && reader.GetBoolean(10);
                var status = reader.IsDBNull(11) ? null : reader.GetString(11);

                var driverId = driverPageId.HasValue ? GenerateGuidFromPageId(driverPageId.Value) : (Guid?)null;
                var driverName = BuildDriverName(firstName, lastName) ?? driverTitle ?? "Unknown Driver";
                var positionNum = ParsePositionNum(position);

                builder.Add(new ClassificationRow(
                    ResultId: resultId,
                    PositionText: position,
                    PositionNum: positionNum,
                    DriverId: driverId,
                    DriverName: driverName,
                    TeamId: teamId,
                    TeamName: teamName,
                    CarNumber: carNumber,
                    IsPolePosition: isPolePosition,
                    IsFastestLap: isFastestLap,
                    Status: status));
            }

            return builder.ToImmutable();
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
