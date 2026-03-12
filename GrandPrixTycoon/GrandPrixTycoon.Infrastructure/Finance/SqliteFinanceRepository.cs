using GrandPrixTycoon.Application.Finance;
using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Finance;

public sealed class SqliteFinanceRepository : IFinanceRepository
{
    private readonly SqliteGameStateDatabase _db;

    public SqliteFinanceRepository(SqliteGameStateDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<TeamFinanceState?> GetStateAsync(Guid gameId, int teamId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = "SELECT team_id, treasury, season_budget, last_processed_month FROM finance_state WHERE team_id = @teamId";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
            return null;

        return new TeamFinanceState(
            reader.GetInt32(0),
            (decimal)reader.GetDouble(1),
            (decimal)reader.GetDouble(2),
            reader.GetInt32(3));
    }

    public async Task<IReadOnlyList<TeamFinanceState>> GetAllStatesAsync(Guid gameId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = "SELECT team_id, treasury, season_budget, last_processed_month FROM finance_state ORDER BY team_id";
        await using var cmd = new SqliteCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<TeamFinanceState>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new TeamFinanceState(
                reader.GetInt32(0),
                (decimal)reader.GetDouble(1),
                (decimal)reader.GetDouble(2),
                reader.GetInt32(3)));
        }
        return results;
    }

    public async Task UpsertStateAsync(Guid gameId, TeamFinanceState state, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            INSERT OR REPLACE INTO finance_state (team_id, treasury, season_budget, last_processed_month)
            VALUES (@teamId, @treasury, @seasonBudget, @lastProcessedMonth)";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@teamId", state.TeamId);
        cmd.Parameters.AddWithValue("@treasury", (double)state.Treasury);
        cmd.Parameters.AddWithValue("@seasonBudget", (double)state.SeasonBudget);
        cmd.Parameters.AddWithValue("@lastProcessedMonth", state.LastProcessedMonthKey);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task AddTransactionAsync(Guid gameId, FinancialTransaction tx, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            INSERT INTO finance_transactions (id, team_id, date, amount, category, description, reference_id)
            VALUES (@id, @teamId, @date, @amount, @category, @description, @referenceId)";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", tx.Id.ToString());
        cmd.Parameters.AddWithValue("@teamId", tx.TeamId);
        cmd.Parameters.AddWithValue("@date", tx.Date.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("@amount", (double)tx.Amount);
        cmd.Parameters.AddWithValue("@category", (int)tx.Category);
        cmd.Parameters.AddWithValue("@description", tx.Description);
        cmd.Parameters.AddWithValue("@referenceId", tx.ReferenceId is not null ? tx.ReferenceId : DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<FinancialTransaction>> GetTransactionsAsync(
        Guid gameId, int teamId, int? limit = null, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        var sql = "SELECT id, team_id, date, amount, category, description, reference_id FROM finance_transactions WHERE team_id = @teamId ORDER BY date DESC";
        if (limit.HasValue)
            sql += $" LIMIT {limit.Value}";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<FinancialTransaction>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new FinancialTransaction(
                Guid.Parse(reader.GetString(0)),
                reader.GetInt32(1),
                DateOnly.Parse(reader.GetString(2)),
                (decimal)reader.GetDouble(3),
                (TransactionCategory)reader.GetInt32(4),
                reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6)));
        }
        return results;
    }

    public async Task<bool> ExistsTransactionAsync(
        Guid gameId,
        int teamId,
        TransactionCategory category,
        string referenceId,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(referenceId);

        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT COUNT(1)
            FROM finance_transactions
            WHERE team_id = @teamId
              AND category = @category
              AND reference_id = @referenceId";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        cmd.Parameters.AddWithValue("@category", (int)category);
        cmd.Parameters.AddWithValue("@referenceId", referenceId);

        var count = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false));
        return count > 0;
    }

    public async Task AddObligationAsync(Guid gameId, RecurringObligation obligation, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(obligation);
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            INSERT INTO finance_obligations (id, team_id, name, monthly_amount, category, start_date, end_date, reference_id, is_active)
            VALUES (@id, @teamId, @name, @monthlyAmount, @category, @startDate, @endDate, @referenceId, @isActive)";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", obligation.Id.ToString());
        cmd.Parameters.AddWithValue("@teamId", obligation.TeamId);
        cmd.Parameters.AddWithValue("@name", obligation.Name);
        cmd.Parameters.AddWithValue("@monthlyAmount", (double)obligation.MonthlyAmount);
        cmd.Parameters.AddWithValue("@category", (int)obligation.Category);
        cmd.Parameters.AddWithValue("@startDate", obligation.StartDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("@endDate", obligation.EndDate.HasValue ? obligation.EndDate.Value.ToString("yyyy-MM-dd") : DBNull.Value);
        cmd.Parameters.AddWithValue("@referenceId", obligation.ReferenceId is not null ? obligation.ReferenceId : DBNull.Value);
        cmd.Parameters.AddWithValue("@isActive", obligation.IsActive ? 1 : 0);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<RecurringObligation>> GetActiveObligationsAsync(
        Guid gameId, int teamId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, team_id, name, monthly_amount, category, start_date, end_date, reference_id, is_active
            FROM finance_obligations
            WHERE team_id = @teamId AND is_active = 1
            ORDER BY monthly_amount DESC";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var results = new List<RecurringObligation>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new RecurringObligation(
                Guid.Parse(reader.GetString(0)),
                reader.GetInt32(1),
                reader.GetString(2),
                (decimal)reader.GetDouble(3),
                (TransactionCategory)reader.GetInt32(4),
                DateOnly.Parse(reader.GetString(5)),
                reader.IsDBNull(6) ? null : DateOnly.Parse(reader.GetString(6)),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.GetInt32(8) != 0));
        }
        return results;
    }

    public async Task<RecurringObligation?> GetObligationByReferenceAsync(
        Guid gameId,
        int teamId,
        string referenceId,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(referenceId);

        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, team_id, name, monthly_amount, category, start_date, end_date, reference_id, is_active
            FROM finance_obligations
            WHERE team_id = @teamId AND reference_id = @referenceId
            LIMIT 1";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        cmd.Parameters.AddWithValue("@referenceId", referenceId);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
            return null;

        return new RecurringObligation(
            Guid.Parse(reader.GetString(0)),
            reader.GetInt32(1),
            reader.GetString(2),
            (decimal)reader.GetDouble(3),
            (TransactionCategory)reader.GetInt32(4),
            DateOnly.Parse(reader.GetString(5)),
            reader.IsDBNull(6) ? null : DateOnly.Parse(reader.GetString(6)),
            reader.IsDBNull(7) ? null : reader.GetString(7),
            reader.GetInt32(8) != 0);
    }

    public async Task UpdateObligationAsync(Guid gameId, RecurringObligation obligation, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(obligation);
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            UPDATE finance_obligations
            SET name = @name, monthly_amount = @monthlyAmount, category = @category,
                start_date = @startDate, end_date = @endDate, reference_id = @referenceId, is_active = @isActive
            WHERE id = @id";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", obligation.Id.ToString());
        cmd.Parameters.AddWithValue("@name", obligation.Name);
        cmd.Parameters.AddWithValue("@monthlyAmount", (double)obligation.MonthlyAmount);
        cmd.Parameters.AddWithValue("@category", (int)obligation.Category);
        cmd.Parameters.AddWithValue("@startDate", obligation.StartDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("@endDate", obligation.EndDate.HasValue ? obligation.EndDate.Value.ToString("yyyy-MM-dd") : DBNull.Value);
        cmd.Parameters.AddWithValue("@referenceId", obligation.ReferenceId is not null ? obligation.ReferenceId : DBNull.Value);
        cmd.Parameters.AddWithValue("@isActive", obligation.IsActive ? 1 : 0);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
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
