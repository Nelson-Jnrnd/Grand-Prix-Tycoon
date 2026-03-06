using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Domain.Championship;
using GrandPrixTycoon.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Championship;

public sealed class SqliteChampionshipRepository : IChampionshipRepository
{
    private readonly SqliteGameStateDatabase _db;

    public SqliteChampionshipRepository(SqliteGameStateDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<CompletedRace>> GetCompletedRacesAsync(Guid gameId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = "SELECT round, race_id, race_name, completed_at FROM championship_completed_races ORDER BY round";
        await using var cmd = new SqliteCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<CompletedRace>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new CompletedRace(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetString(2),
                DateTimeOffset.Parse(reader.GetString(3))));
        }
        return results;
    }

    public async Task<IReadOnlyList<DriverRaceResult>> GetAllResultsAsync(Guid gameId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT round, driver_page_id, driver_name, team_id, team_name,
                   finish_position, points_awarded, is_classified
            FROM championship_driver_results
            ORDER BY round, finish_position";
        await using var cmd = new SqliteCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<DriverRaceResult>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new DriverRaceResult(
                reader.GetInt32(0),
                reader.IsDBNull(1) ? null : reader.GetInt64(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetInt32(3),
                reader.GetString(4),
                reader.GetInt32(5),
                (decimal)reader.GetDouble(6),
                reader.GetInt32(7) != 0));
        }
        return results;
    }

    public async Task<bool> IsRoundCompletedAsync(Guid gameId, int round, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = "SELECT COUNT(1) FROM championship_completed_races WHERE round = @round";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@round", round);

        var count = (long)(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false))!;
        return count > 0;
    }

    public async Task AddRaceResultAsync(
        Guid gameId,
        CompletedRace race,
        IReadOnlyList<DriverRaceResult> results,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(race);
        ArgumentNullException.ThrowIfNull(results);

        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        using var tx = connection.BeginTransaction();

        // Insert completed race marker
        const string raceSql = @"
            INSERT INTO championship_completed_races (round, race_id, race_name, completed_at)
            VALUES (@round, @raceId, @raceName, @completedAt)";
        await using (var cmd = new SqliteCommand(raceSql, connection, tx))
        {
            cmd.Parameters.AddWithValue("@round", race.Round);
            cmd.Parameters.AddWithValue("@raceId", race.RaceId);
            cmd.Parameters.AddWithValue("@raceName", race.RaceName);
            cmd.Parameters.AddWithValue("@completedAt", race.CompletedAt.ToString("o"));
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        // Insert all driver results
        const string resultSql = @"
            INSERT INTO championship_driver_results
                (round, driver_page_id, driver_name, team_id, team_name, finish_position, points_awarded, is_classified)
            VALUES
                (@round, @driverPageId, @driverName, @teamId, @teamName, @finishPosition, @pointsAwarded, @isClassified)";

        foreach (var result in results)
        {
            await using var cmd = new SqliteCommand(resultSql, connection, tx);
            cmd.Parameters.AddWithValue("@round", result.Round);
            cmd.Parameters.AddWithValue("@driverPageId", result.DriverPageId.HasValue ? result.DriverPageId.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@driverName", result.DriverName);
            cmd.Parameters.AddWithValue("@teamId", result.TeamId.HasValue ? result.TeamId.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@teamName", result.TeamName);
            cmd.Parameters.AddWithValue("@finishPosition", result.FinishPosition);
            cmd.Parameters.AddWithValue("@pointsAwarded", (double)result.PointsAwarded);
            cmd.Parameters.AddWithValue("@isClassified", result.IsClassified ? 1 : 0);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        tx.Commit();
    }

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
