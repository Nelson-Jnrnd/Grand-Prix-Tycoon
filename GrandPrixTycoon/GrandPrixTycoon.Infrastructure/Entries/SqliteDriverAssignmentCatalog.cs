using System.Collections.Immutable;
using System.Security.Cryptography;
using GrandPrixTycoon.Application.Entries;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Entries
{
    public sealed class SqliteDriverAssignmentCatalog : IDriverAssignmentCatalog
    {
        private readonly string _databasePath;
        private readonly Lazy<Task<ImmutableList<DriverAssignment>>> _cache;

        public SqliteDriverAssignmentCatalog(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
            _cache = new Lazy<Task<ImmutableList<DriverAssignment>>>(LoadAsync);
        }

        public async Task<IReadOnlyList<DriverAssignment>> GetByEntryIdAsync(int entryId, CancellationToken ct = default)
        {
            var list = await _cache.Value.ConfigureAwait(false);
            return [.. list.Where(a => a.EntryId == entryId)];
        }

        public async Task<IReadOnlyList<DriverAssignment>> GetByDriverIdAsync(Guid driverId, CancellationToken ct = default)
        {
            var list = await _cache.Value.ConfigureAwait(false);
            return [.. list.Where(a => a.DriverId == driverId)];
        }

        private async Task<ImmutableList<DriverAssignment>> LoadAsync()
        {
            var builder = ImmutableList.CreateBuilder<DriverAssignment>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            const string query = @"
                SELECT ed.id, ed.entry_id, ed.driver_pageid, d.first_name, d.last_name, ed.position, ed.points
                FROM entry_drivers ed
                LEFT JOIN drivers d ON ed.driver_id = d.id";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var id = reader.GetInt32(0);
                var entryId = reader.GetInt32(1);
                var driverPageId = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2);
                var firstName = reader.IsDBNull(3) ? null : reader.GetString(3);
                var lastName = reader.IsDBNull(4) ? null : reader.GetString(4);
                var position = reader.IsDBNull(5) ? null : reader.GetString(5);
                var points = reader.IsDBNull(6) ? (decimal?)null : (decimal)reader.GetDouble(6);

                var driverId = driverPageId.HasValue ? GenerateGuidFromPageId(driverPageId.Value) : (Guid?)null;
                var driverName = BuildDriverName(firstName, lastName);

                var assignment = new DriverAssignment(id, entryId, driverId, driverName, position, points);
                builder.Add(assignment);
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
