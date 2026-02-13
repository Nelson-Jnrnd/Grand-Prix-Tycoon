using System.Collections.Immutable;
using System.Security.Cryptography;
using GrandPrixTycoon.Application.Countries;
using GrandPrixTycoon.Application.Drivers;
using GrandPrixTycoon.Domain.Management.Countries;
using GrandPrixTycoon.Domain.Management.Personnel;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Drivers
{
    public sealed class SqliteDriverCatalog : IDriverCatalog
    {
        private readonly string _databasePath;
        private readonly ICountryCatalog _countryCatalog;
        private readonly Lazy<Task<ImmutableDictionary<Guid, Driver>>> _cache;

        public SqliteDriverCatalog(string databasePath, ICountryCatalog countryCatalog)
        {
            _databasePath = databasePath ?? throw new ArgumentNullException(nameof(databasePath));
            _countryCatalog = countryCatalog ?? throw new ArgumentNullException(nameof(countryCatalog));
            _cache = new Lazy<Task<ImmutableDictionary<Guid, Driver>>>(LoadAsync);
        }

        public async Task<IReadOnlyList<Driver>> GetAllAsync(CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            return [.. dict.Values];
        }

        public async Task<Driver?> FindByIdAsync(Guid id, CancellationToken ct = default)
        {
            var dict = await _cache.Value.ConfigureAwait(false);
            dict.TryGetValue(id, out var driver);
            return driver;
        }

        private async Task<ImmutableDictionary<Guid, Driver>> LoadAsync()
        {
            var builder = ImmutableDictionary.CreateBuilder<Guid, Driver>();

            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            const string query = @"
                SELECT pageid, first_name, last_name, birth_date, nationality, car_number
                FROM drivers
                WHERE first_name IS NOT NULL AND last_name IS NOT NULL";

            await using var command = new SqliteCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var pageId = reader.GetInt32(0);
                var firstName = reader.IsDBNull(1) ? "Unknown" : reader.GetString(1);
                var lastName = reader.IsDBNull(2) ? "Unknown" : reader.GetString(2);
                var birthDateStr = reader.IsDBNull(3) ? null : reader.GetString(3);
                var nationalityName = reader.IsDBNull(4) ? null : reader.GetString(4);
                var carNumber = reader.IsDBNull(5) ? null : reader.GetString(5);

                var id = GenerateGuidFromPageId(pageId);
                var dateOfBirth = ParseBirthDate(birthDateStr);
                var nationality = await ResolveNationalityAsync(nationalityName).ConfigureAwait(false);

                var driver = new Driver(
                    id,
                    firstName,
                    lastName,
                    dateOfBirth,
                    nationality,
                    Gender.Male, // Default to Male as the database doesn't have gender info
                    carNumber
                );

                builder[id] = driver;
            }

            return builder.ToImmutable();
        }

        private static Guid GenerateGuidFromPageId(int pageId)
        {
            var bytes = BitConverter.GetBytes(pageId);
            var hash = MD5.HashData(bytes);
            return new Guid(hash);
        }

        private static DateOnly ParseBirthDate(string? dateStr)
        {
            if (string.IsNullOrWhiteSpace(dateStr))
                return new DateOnly(1990, 1, 1); // Default date

            if (DateOnly.TryParse(dateStr, out var date))
                return date;

            // Try parsing just the year
            if (int.TryParse(dateStr.AsSpan(0, Math.Min(4, dateStr.Length)), out var year) && year > 1900 && year < 2100)
                return new DateOnly(year, 1, 1);

            return new DateOnly(1990, 1, 1); // Default date
        }

        private async Task<Iso2> ResolveNationalityAsync(string? nationalityName)
        {
            if (string.IsNullOrWhiteSpace(nationalityName))
                return new Iso2("XX");

            var country = await _countryCatalog.FindByNameAsync(nationalityName).ConfigureAwait(false);
            return country?.Iso2 ?? new Iso2("XX");
        }
    }
}
