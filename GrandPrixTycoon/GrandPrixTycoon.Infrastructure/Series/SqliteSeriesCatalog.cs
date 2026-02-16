using System.Collections.Immutable;
using GrandPrixTycoon.Application.Series;
using GrandPrixTycoon.Domain.Racing;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Series
{
    public sealed class SqliteSeriesCatalog : ISeriesCatalog
    {
        private readonly string _databasePath;
        private readonly Lazy<Task<ImmutableDictionary<int, Domain.Racing.Series>>> _cache;
        private readonly Lazy<Task<ImmutableList<SeriesSummary>>> _summariesCache;

        public SqliteSeriesCatalog(string databasePath)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
            _cache = new Lazy<Task<ImmutableDictionary<int, Domain.Racing.Series>>>(LoadAsync);
            _summariesCache = new Lazy<Task<ImmutableList<SeriesSummary>>>(LoadSummariesAsync);
        }

        public async Task<IReadOnlyList<Domain.Racing.Series>> GetAllAsync(CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return [.. dict.Values];
        }

        public async Task<Domain.Racing.Series?> FindByIdAsync(int id, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            dict.TryGetValue(id, out var series);
            return series;
        }

        public async Task<IReadOnlyList<SeriesSummary>> GetAllSummariesAsync(CancellationToken ct = default)
        {
            return await _summariesCache.Value.ConfigureAwait(false);
        }

        private async Task<ImmutableDictionary<int, Domain.Racing.Series>> LoadAsync()
        {
            var builder = ImmutableDictionary.CreateBuilder<int, Domain.Racing.Series>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            const string query = @"
                SELECT id, name, tier, region
                FROM series";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var id = reader.GetInt32(0);
                var name = reader.IsDBNull(1) ? "Unknown" : reader.GetString(1);
                var tier = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2);
                var region = reader.IsDBNull(3) ? null : reader.GetString(3);

                var series = new Domain.Racing.Series(id, name, tier, region);
                builder[id] = series;
            }

            return builder.ToImmutable();
        }

        private async Task<ImmutableList<SeriesSummary>> LoadSummariesAsync()
        {
            var builder = ImmutableList.CreateBuilder<SeriesSummary>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            const string query = @"
                SELECT s.id, s.name, MIN(se.year) AS first_year, MAX(se.year) AS last_year, s.tier, s.region
                FROM series s
                LEFT JOIN seasons se ON s.id = se.series_id
                GROUP BY s.id, s.name, s.tier, s.region";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var id = reader.GetInt32(0);
                var name = reader.IsDBNull(1) ? "Unknown" : reader.GetString(1);
                var firstYear = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2);
                var lastYear = reader.IsDBNull(3) ? (int?)null : reader.GetInt32(3);
                var tier = reader.IsDBNull(4) ? (int?)null : reader.GetInt32(4);
                var region = reader.IsDBNull(5) ? null : reader.GetString(5);

                builder.Add(new SeriesSummary(id, name, firstYear, lastYear, tier, region));
            }

            return builder.ToImmutable();
        }
    }
}
