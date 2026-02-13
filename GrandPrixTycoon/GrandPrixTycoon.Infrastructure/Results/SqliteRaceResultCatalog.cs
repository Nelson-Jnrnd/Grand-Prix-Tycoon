using System.Collections.Immutable;
using System.Security.Cryptography;
using GrandPrixTycoon.Application.Results;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Results
{
    public sealed class SqliteRaceResultCatalog : IRaceResultCatalog
    {
        private readonly string _databasePath;
        private readonly Lazy<Task<ImmutableList<RaceResult>>> _cache;

        public SqliteRaceResultCatalog(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
            _cache = new Lazy<Task<ImmutableList<RaceResult>>>(LoadAsync);
        }

        public async Task<IReadOnlyList<RaceResult>> GetByRaceIdAsync(int raceId, CancellationToken ct = default)
        {
            var list = await _cache.Value.ConfigureAwait(false);
            return [.. list.Where(r => r.RaceId == raceId)];
        }

        public async Task<IReadOnlyList<RaceResult>> GetByDriverIdAsync(Guid driverId, CancellationToken ct = default)
        {
            var list = await _cache.Value.ConfigureAwait(false);
            return [.. list.Where(r => r.DriverId == driverId)];
        }

        private async Task<ImmutableList<RaceResult>> LoadAsync()
        {
            var builder = ImmutableList.CreateBuilder<RaceResult>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            const string query = @"
                SELECT r.id, r.race_id, r.driver_pageid, d.first_name, d.last_name,
                       r.position, r.is_pole_position, r.is_fastest_lap, r.status
                FROM results r
                LEFT JOIN drivers d ON r.driver_id = d.id";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var id = reader.GetInt32(0);
                var raceId = reader.GetInt32(1);
                var driverPageId = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2);
                var firstName = reader.IsDBNull(3) ? null : reader.GetString(3);
                var lastName = reader.IsDBNull(4) ? null : reader.GetString(4);
                var position = reader.IsDBNull(5) ? "DNF" : reader.GetString(5);
                var isPolePosition = !reader.IsDBNull(6) && reader.GetBoolean(6);
                var isFastestLap = !reader.IsDBNull(7) && reader.GetBoolean(7);
                var status = reader.IsDBNull(8) ? null : reader.GetString(8);

                var driverId = driverPageId.HasValue ? GenerateGuidFromPageId(driverPageId.Value) : (Guid?)null;
                var driverName = BuildDriverName(firstName, lastName);

                var result = new RaceResult(id, raceId, driverId, driverName, position, isPolePosition, isFastestLap, status);
                builder.Add(result);
            }

            return builder.ToImmutable();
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
