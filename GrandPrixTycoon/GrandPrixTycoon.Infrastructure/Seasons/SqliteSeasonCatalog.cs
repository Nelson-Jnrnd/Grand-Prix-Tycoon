using System.Collections.Immutable;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Seasons
{
    public sealed class SqliteSeasonCatalog : ISeasonCatalog
    {
        private readonly string _databasePath;
        private readonly Lazy<Task<ImmutableDictionary<int, Season>>> _cache;

        public SqliteSeasonCatalog(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
            _cache = new Lazy<Task<ImmutableDictionary<int, Season>>>(LoadAsync);
        }

        public async Task<IReadOnlyList<Season>> GetAllAsync(CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return [.. dict.Values];
        }

        public async Task<Season?> FindByIdAsync(int id, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            dict.TryGetValue(id, out var season);
            return season;
        }

        public async Task<IReadOnlyList<Season>> GetBySeriesIdAsync(int seriesId, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return [.. dict.Values.Where(s => s.SeriesId == seriesId)];
        }

        private async Task<ImmutableDictionary<int, Season>> LoadAsync()
        {
            var builder = ImmutableDictionary.CreateBuilder<int, Season>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            const string query = @"
                SELECT s.id, s.series_id, se.name, s.year
                FROM seasons s
                JOIN series se ON s.series_id = se.id";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var id = reader.GetInt32(0);
                var seriesId = reader.GetInt32(1);
                var seriesName = reader.IsDBNull(2) ? "Unknown" : reader.GetString(2);
                var year = reader.GetInt32(3);

                var season = new Season(id, seriesId, seriesName, year);
                builder[id] = season;
            }

            return builder.ToImmutable();
        }
    }
}
