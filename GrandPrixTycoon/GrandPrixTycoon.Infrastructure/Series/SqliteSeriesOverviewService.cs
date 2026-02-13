using System.Collections.Immutable;
using System.Security.Cryptography;
using GrandPrixTycoon.Application.Series;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Series
{
    public sealed class SqliteSeriesOverviewService : ISeriesOverviewService
    {
        private readonly string _databasePath;

        public SqliteSeriesOverviewService(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
        }

        public async Task<IReadOnlyList<SeasonListItem>> GetSeasonsForSeriesAsync(int seriesId, CancellationToken ct = default)
        {
            var builder = ImmutableList.CreateBuilder<SeasonListItem>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // Get seasons with their latest race (max race_order)
            const string query = @"
                SELECT
                    s.id,
                    s.year,
                    r.id AS latest_race_id,
                    r.race_name AS latest_race_name
                FROM seasons s
                LEFT JOIN (
                    SELECT season_id, id, race_name, race_order,
                           ROW_NUMBER() OVER (PARTITION BY season_id ORDER BY race_order DESC) AS rn
                    FROM races
                ) r ON s.id = r.season_id AND r.rn = 1
                WHERE s.series_id = @seriesId
                ORDER BY s.year DESC";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seriesId", seriesId);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var id = reader.GetInt32(0);
                var year = reader.GetInt32(1);
                var latestRaceId = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2);
                var latestRaceName = reader.IsDBNull(3) ? null : reader.GetString(3);

                builder.Add(new SeasonListItem(id, year, latestRaceId, latestRaceName));
            }

            return builder.ToImmutable();
        }

        public async Task<LatestSeasonStats> GetLatestSeasonStatsAsync(int seriesId, CancellationToken ct = default)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            // First, get the latest season
            var latestSeasonId = await GetLatestSeasonIdAsync(connection, seriesId, ct).ConfigureAwait(false);
            if (latestSeasonId is null)
            {
                return new LatestSeasonStats(null, null, 0, 0, null, null);
            }

            var latestYear = await GetSeasonYearAsync(connection, latestSeasonId.Value, ct).ConfigureAwait(false);
            var (teamCount, driverCount) = await GetParticipationCountsAsync(connection, latestSeasonId.Value, ct).ConfigureAwait(false);
            var driversChampion = await GetDriversChampionAsync(connection, latestSeasonId.Value, ct).ConfigureAwait(false);
            var teamsChampion = await GetTeamsChampionAsync(connection, latestSeasonId.Value, ct).ConfigureAwait(false);

            return new LatestSeasonStats(latestSeasonId, latestYear, teamCount, driverCount, driversChampion, teamsChampion);
        }

        private static async Task<int?> GetLatestSeasonIdAsync(SqliteConnection connection, int seriesId, CancellationToken ct)
        {
            const string query = @"
                SELECT id FROM seasons
                WHERE series_id = @seriesId
                ORDER BY year DESC
                LIMIT 1";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seriesId", seriesId);

            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? null : Convert.ToInt32(result);
        }

        private static async Task<int?> GetSeasonYearAsync(SqliteConnection connection, int seasonId, CancellationToken ct)
        {
            const string query = "SELECT year FROM seasons WHERE id = @seasonId";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);

            var result = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
            return result is null or DBNull ? null : Convert.ToInt32(result);
        }

        private static async Task<(int TeamCount, int DriverCount)> GetParticipationCountsAsync(
            SqliteConnection connection, int seasonId, CancellationToken ct)
        {
            // Count distinct teams using fallback: team_id -> team_norm -> team_name
            const string teamCountQuery = @"
                SELECT COUNT(DISTINCT COALESCE(team_id, team_norm, team_name))
                FROM entries
                WHERE season_id = @seasonId
                  AND COALESCE(team_id, team_norm, team_name) IS NOT NULL";

            await using var teamCommand = new SqliteCommand(teamCountQuery, connection);
            teamCommand.Parameters.AddWithValue("@seasonId", seasonId);
            var teamCountResult = await teamCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
            var teamCount = teamCountResult is null or DBNull ? 0 : Convert.ToInt32(teamCountResult);

            // Count distinct drivers using fallback: driver_id -> driver_pageid -> driver_title
            const string driverCountQuery = @"
                SELECT COUNT(DISTINCT COALESCE(ed.driver_id, ed.driver_pageid, ed.driver_title))
                FROM entry_drivers ed
                JOIN entries e ON ed.entry_id = e.id
                WHERE e.season_id = @seasonId
                  AND COALESCE(ed.driver_id, ed.driver_pageid, ed.driver_title) IS NOT NULL";

            await using var driverCommand = new SqliteCommand(driverCountQuery, connection);
            driverCommand.Parameters.AddWithValue("@seasonId", seasonId);
            var driverCountResult = await driverCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
            var driverCount = driverCountResult is null or DBNull ? 0 : Convert.ToInt32(driverCountResult);

            return (teamCount, driverCount);
        }

        private static async Task<ChampionInfo?> GetDriversChampionAsync(
            SqliteConnection connection, int seasonId, CancellationToken ct)
        {
            // Drivers' champion = driver with most points in the season
            const string query = @"
                SELECT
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
                HAVING total_points > 0
                ORDER BY total_points DESC
                LIMIT 1";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                return null;

            var firstName = reader.IsDBNull(0) ? null : reader.GetString(0);
            var lastName = reader.IsDBNull(1) ? null : reader.GetString(1);
            var driverPageId = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2);
            var driverTitle = reader.IsDBNull(3) ? null : reader.GetString(3);

            var name = BuildDriverName(firstName, lastName) ?? driverTitle ?? "Unknown";
            var driverId = driverPageId.HasValue ? GenerateGuidFromPageId(driverPageId.Value) : (Guid?)null;

            return new ChampionInfo(name, driverId, null);
        }

        private static async Task<ChampionInfo?> GetTeamsChampionAsync(
            SqliteConnection connection, int seasonId, CancellationToken ct)
        {
            // Teams' champion = team with most points in the season
            // Sum points from all their drivers
            const string query = @"
                SELECT
                    e.team_id,
                    e.team_name,
                    e.team_norm,
                    SUM(COALESCE(ed.points, 0)) AS total_points
                FROM entries e
                JOIN entry_drivers ed ON e.id = ed.entry_id
                WHERE e.season_id = @seasonId
                GROUP BY COALESCE(e.team_id, e.team_norm, e.team_name)
                HAVING total_points > 0
                ORDER BY total_points DESC
                LIMIT 1";

            await using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@seasonId", seasonId);

            await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                return null;

            var teamId = reader.IsDBNull(0) ? (int?)null : reader.GetInt32(0);
            var teamName = reader.IsDBNull(1) ? null : reader.GetString(1);
            var teamNorm = reader.IsDBNull(2) ? null : reader.GetString(2);

            var name = teamName ?? teamNorm ?? "Unknown";

            return new ChampionInfo(name, null, teamId);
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
