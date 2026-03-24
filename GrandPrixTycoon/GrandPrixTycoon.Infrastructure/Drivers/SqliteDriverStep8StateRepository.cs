using System.Text.Json;
using GrandPrixTycoon.Application.Game.Drivers;
using GrandPrixTycoon.Domain.Simulation.Drivers;
using GrandPrixTycoon.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Drivers;

public sealed class SqliteDriverStep8StateRepository : IDriverStep8StateRepository
{
    private readonly SqliteGameStateDatabase _db;

    public SqliteDriverStep8StateRepository(SqliteGameStateDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<PersistedDriverObservabilitySnapshot?> GetObservabilityStateAsync(
        Guid gameId,
        int observerOrganizationId,
        long driverPageId,
        CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = """
            SELECT observer_organization_id, driver_page_id, driver_name, schema_version, state_json, updated_at
            FROM driver_observability_state
            WHERE observer_organization_id = @observerOrganizationId
              AND driver_page_id = @driverPageId
            """;

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@observerOrganizationId", observerOrganizationId);
        cmd.Parameters.AddWithValue("@driverPageId", driverPageId);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        return ReadObservabilitySnapshot(reader);
    }

    public async Task<IReadOnlyList<PersistedDriverObservabilitySnapshot>> GetObservabilityStatesAsync(
        Guid gameId,
        int observerOrganizationId,
        CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = """
            SELECT observer_organization_id, driver_page_id, driver_name, schema_version, state_json, updated_at
            FROM driver_observability_state
            WHERE observer_organization_id = @observerOrganizationId
            ORDER BY updated_at DESC, driver_name
            """;

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@observerOrganizationId", observerOrganizationId);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<PersistedDriverObservabilitySnapshot>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(ReadObservabilitySnapshot(reader));
        }

        return results;
    }

    public async Task UpsertObservabilityStateAsync(
        Guid gameId,
        PersistedDriverObservabilitySnapshot snapshot,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ValidateObservabilitySnapshot(snapshot);

        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = """
            INSERT INTO driver_observability_state
                (observer_organization_id, driver_page_id, driver_name, schema_version, state_json, updated_at)
            VALUES
                (@observerOrganizationId, @driverPageId, @driverName, @schemaVersion, @stateJson, @updatedAt)
            ON CONFLICT(observer_organization_id, driver_page_id) DO UPDATE SET
                driver_name = excluded.driver_name,
                schema_version = excluded.schema_version,
                state_json = excluded.state_json,
                updated_at = excluded.updated_at
            """;

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@observerOrganizationId", snapshot.ObserverOrganizationId);
        cmd.Parameters.AddWithValue("@driverPageId", snapshot.DriverPageId);
        cmd.Parameters.AddWithValue("@driverName", snapshot.DriverName);
        cmd.Parameters.AddWithValue("@schemaVersion", snapshot.SchemaVersion);
        cmd.Parameters.AddWithValue("@stateJson", Serialize(snapshot.ObservabilityState));
        cmd.Parameters.AddWithValue("@updatedAt", snapshot.UpdatedAtUtc.ToString("o"));
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<long, PersistedDriverDynamicStateSnapshot>> GetDynamicStatesAsync(
        Guid gameId,
        IReadOnlyCollection<long> driverPageIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(driverPageIds);

        if (driverPageIds.Count == 0)
        {
            return new Dictionary<long, PersistedDriverDynamicStateSnapshot>();
        }

        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        var distinctIds = driverPageIds.Distinct().OrderBy(static id => id).ToList();
        var parameterNames = distinctIds.Select((_, index) => $"@driverPageId{index}").ToList();
        var sql = $"""
            SELECT driver_page_id, schema_version, state_json, updated_at
            FROM driver_dynamic_state
            WHERE driver_page_id IN ({string.Join(", ", parameterNames)})
            """;

        await using var cmd = new SqliteCommand(sql, connection);
        for (var index = 0; index < distinctIds.Count; index++)
        {
            cmd.Parameters.AddWithValue(parameterNames[index], distinctIds[index]);
        }

        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        var results = new Dictionary<long, PersistedDriverDynamicStateSnapshot>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            var snapshot = ReadDynamicSnapshot(reader);
            results[snapshot.DriverPageId] = snapshot;
        }

        return results;
    }

    public async Task UpsertDynamicStatesAsync(
        Guid gameId,
        IReadOnlyCollection<PersistedDriverDynamicStateSnapshot> snapshots,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(snapshots);

        if (snapshots.Count == 0)
        {
            return;
        }

        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(ct).ConfigureAwait(false);

        const string sql = """
            INSERT INTO driver_dynamic_state
                (driver_page_id, schema_version, state_json, updated_at)
            VALUES
                (@driverPageId, @schemaVersion, @stateJson, @updatedAt)
            ON CONFLICT(driver_page_id) DO UPDATE SET
                schema_version = excluded.schema_version,
                state_json = excluded.state_json,
                updated_at = excluded.updated_at
            """;

        foreach (var snapshot in snapshots)
        {
            ValidateDynamicSnapshot(snapshot);

            await using var cmd = new SqliteCommand(sql, connection, transaction);
            cmd.Parameters.AddWithValue("@driverPageId", snapshot.DriverPageId);
            cmd.Parameters.AddWithValue("@schemaVersion", snapshot.SchemaVersion);
            cmd.Parameters.AddWithValue("@stateJson", Serialize(snapshot.DynamicState));
            cmd.Parameters.AddWithValue("@updatedAt", snapshot.UpdatedAtUtc.ToString("o"));
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        await transaction.CommitAsync(ct).ConfigureAwait(false);
    }

    private static PersistedDriverObservabilitySnapshot ReadObservabilitySnapshot(SqliteDataReader reader)
    {
        var observerOrganizationId = reader.GetInt32(0);
        var driverPageId = reader.GetInt64(1);
        var driverName = reader.GetString(2);
        var schemaVersion = reader.GetInt32(3);
        var state = Deserialize<DriverObservabilityState>(reader.GetString(4), "driver observability state");
        var updatedAtUtc = DateTimeOffset.Parse(reader.GetString(5));

        return new PersistedDriverObservabilitySnapshot(
            observerOrganizationId,
            driverPageId,
            driverName,
            state,
            schemaVersion,
            updatedAtUtc);
    }

    private static PersistedDriverDynamicStateSnapshot ReadDynamicSnapshot(SqliteDataReader reader)
    {
        var driverPageId = reader.GetInt64(0);
        var schemaVersion = reader.GetInt32(1);
        var state = Deserialize<DriverDynamicState>(reader.GetString(2), "driver dynamic state");
        var updatedAtUtc = DateTimeOffset.Parse(reader.GetString(3));

        return new PersistedDriverDynamicStateSnapshot(
            driverPageId,
            state,
            schemaVersion,
            updatedAtUtc);
    }

    private static void ValidateObservabilitySnapshot(PersistedDriverObservabilitySnapshot snapshot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot.DriverName);
        if (snapshot.ObservabilityState.DriverPageId != snapshot.DriverPageId)
        {
            throw new InvalidOperationException("Persisted observability snapshot driver id does not match the state payload.");
        }

        if (snapshot.ObservabilityState.ObserverOrganizationId != snapshot.ObserverOrganizationId)
        {
            throw new InvalidOperationException("Persisted observability snapshot observer id does not match the state payload.");
        }
    }

    private static void ValidateDynamicSnapshot(PersistedDriverDynamicStateSnapshot snapshot)
    {
        if (snapshot.DriverPageId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(snapshot.DriverPageId), "Persisted dynamic state requires a stable driver page id.");
        }
    }

    private static string Serialize<T>(T value) =>
        JsonSerializer.Serialize(value, DriverStep8PersistenceJson.Options);

    private static T Deserialize<T>(string json, string payloadName) =>
        JsonSerializer.Deserialize<T>(json, DriverStep8PersistenceJson.Options)
        ?? throw new InvalidDataException($"Stored {payloadName} payload could not be deserialized.");

    private SqliteConnection OpenConnection(Guid gameId)
    {
        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = _db.GetDatabasePath(gameId),
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true
        }.ToString();

        return new SqliteConnection(cs);
    }
}
