using GrandPrixTycoon.Application.Negotiations;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Domain.Management.Negotiations;
using GrandPrixTycoon.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Negotiations;

public sealed class SqliteNegotiationRepository : INegotiationRepository
{
    private readonly SqliteGameStateDatabase _db;

    public SqliteNegotiationRepository(SqliteGameStateDatabase db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<Negotiation?> GetByIdAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        var negotiation = await QueryNegotiationAsync(connection, negotiationId, ct).ConfigureAwait(false);
        if (negotiation is null) return null;

        await LoadProposalsAsync(connection, negotiation, ct).ConfigureAwait(false);
        return negotiation;
    }

    public async Task<IReadOnlyList<Negotiation>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = @"
            SELECT id, contract_id, team_id, person_name, role, status, created_at, updated_at
            FROM negotiations WHERE team_id = @teamId ORDER BY updated_at DESC";

        var negotiations = await QueryNegotiationsAsync(connection, sql,
            cmd => cmd.Parameters.AddWithValue("@teamId", teamId), ct).ConfigureAwait(false);

        foreach (var n in negotiations)
            await LoadProposalsAsync(connection, n, ct).ConfigureAwait(false);

        return negotiations;
    }

    public async Task<Negotiation?> GetActiveForContractAsync(Guid gameId, Guid contractId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        // Active statuses: Draft=0, Sent=1, AwaitingResponse=2, CounterReceived=3, Accepted=4
        const string sql = @"
            SELECT id, contract_id, team_id, person_name, role, status, created_at, updated_at
            FROM negotiations
            WHERE contract_id = @contractId AND status IN (0,1,2,3,4)
            ORDER BY created_at DESC LIMIT 1";

        var list = await QueryNegotiationsAsync(connection, sql,
            cmd => cmd.Parameters.AddWithValue("@contractId", contractId.ToString()), ct).ConfigureAwait(false);

        var negotiation = list.FirstOrDefault();
        if (negotiation is not null)
            await LoadProposalsAsync(connection, negotiation, ct).ConfigureAwait(false);

        return negotiation;
    }

    public async Task AddAsync(Guid gameId, Negotiation negotiation, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        using var tx = connection.BeginTransaction();
        await InsertNegotiationAsync(connection, tx, negotiation, ct).ConfigureAwait(false);
        foreach (var proposal in negotiation.Proposals)
            await InsertProposalAsync(connection, tx, proposal, ct).ConfigureAwait(false);
        tx.Commit();
    }

    public async Task UpdateAsync(Guid gameId, Negotiation negotiation, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        using var tx = connection.BeginTransaction();
        await UpdateNegotiationRowAsync(connection, tx, negotiation, ct).ConfigureAwait(false);
        // Upsert all proposals (delete missing, insert/update existing)
        await DeleteProposalsAsync(connection, tx, negotiation.Id, ct).ConfigureAwait(false);
        foreach (var proposal in negotiation.Proposals)
            await InsertProposalAsync(connection, tx, proposal, ct).ConfigureAwait(false);
        tx.Commit();
    }

    public async Task DeleteAsync(Guid gameId, Guid negotiationId, CancellationToken ct = default)
    {
        await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
        await using var connection = OpenConnection(gameId);
        await connection.OpenAsync(ct).ConfigureAwait(false);

        const string sql = "DELETE FROM negotiations WHERE id = @id";
        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", negotiationId.ToString());
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    // --- Private helpers ---

    private SqliteConnection OpenConnection(Guid gameId)
    {
        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = _db.GetDatabasePath(gameId),
            Mode = SqliteOpenMode.ReadWrite
        }.ToString();
        return new SqliteConnection(cs);
    }

    private static async Task<Negotiation?> QueryNegotiationAsync(SqliteConnection connection, Guid id, CancellationToken ct)
    {
        const string sql = @"
            SELECT id, contract_id, team_id, person_name, role, status, created_at, updated_at
            FROM negotiations WHERE id = @id";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", id.ToString());

        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false) ? ReadNegotiation(reader) : null;
    }

    private static async Task<List<Negotiation>> QueryNegotiationsAsync(
        SqliteConnection connection, string sql, Action<SqliteCommand> paramSetup, CancellationToken ct)
    {
        await using var cmd = new SqliteCommand(sql, connection);
        paramSetup(cmd);

        var results = new List<Negotiation>();
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
            results.Add(ReadNegotiation(reader));
        return results;
    }

    private static async Task LoadProposalsAsync(SqliteConnection connection, Negotiation negotiation, CancellationToken ct)
    {
        const string sql = @"
            SELECT id, negotiation_id, proposed_by, proposed_at,
                   offered_start_date, offered_end_date, offered_salary,
                   offered_clauses_json, response, notes
            FROM negotiation_proposals
            WHERE negotiation_id = @negotiationId
            ORDER BY proposed_at ASC";

        await using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@negotiationId", negotiation.Id.ToString());

        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
            negotiation.LoadProposal(ReadProposal(reader));
    }

    private static async Task InsertNegotiationAsync(SqliteConnection connection, SqliteTransaction tx, Negotiation n, CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO negotiations (id, contract_id, team_id, person_name, role, status, created_at, updated_at)
            VALUES (@id, @contractId, @teamId, @personName, @role, @status, @createdAt, @updatedAt)";

        await using var cmd = new SqliteCommand(sql, connection, tx);
        SetNegotiationParams(cmd, n);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static async Task UpdateNegotiationRowAsync(SqliteConnection connection, SqliteTransaction tx, Negotiation n, CancellationToken ct)
    {
        const string sql = @"
            UPDATE negotiations SET
                status = @status, updated_at = @updatedAt
            WHERE id = @id";

        await using var cmd = new SqliteCommand(sql, connection, tx);
        cmd.Parameters.AddWithValue("@id", n.Id.ToString());
        cmd.Parameters.AddWithValue("@status", (int)n.Status);
        cmd.Parameters.AddWithValue("@updatedAt", n.UpdatedAt.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static void SetNegotiationParams(SqliteCommand cmd, Negotiation n)
    {
        cmd.Parameters.AddWithValue("@id", n.Id.ToString());
        cmd.Parameters.AddWithValue("@contractId", n.ContractId.ToString());
        cmd.Parameters.AddWithValue("@teamId", n.TeamId);
        cmd.Parameters.AddWithValue("@personName", n.PersonName);
        cmd.Parameters.AddWithValue("@role", n.Role);
        cmd.Parameters.AddWithValue("@status", (int)n.Status);
        cmd.Parameters.AddWithValue("@createdAt", n.CreatedAt.ToString("O"));
        cmd.Parameters.AddWithValue("@updatedAt", n.UpdatedAt.ToString("O"));
    }

    private static async Task InsertProposalAsync(SqliteConnection connection, SqliteTransaction tx, NegotiationProposal p, CancellationToken ct)
    {
        const string sql = @"
            INSERT INTO negotiation_proposals
                (id, negotiation_id, proposed_by, proposed_at,
                 offered_start_date, offered_end_date, offered_salary,
                 offered_clauses_json, response, notes)
            VALUES
                (@id, @negotiationId, @proposedBy, @proposedAt,
                 @offeredStartDate, @offeredEndDate, @offeredSalary,
                 @offeredClausesJson, @response, @notes)";

        await using var cmd = new SqliteCommand(sql, connection, tx);
        cmd.Parameters.AddWithValue("@id", p.Id.ToString());
        cmd.Parameters.AddWithValue("@negotiationId", p.NegotiationId.ToString());
        cmd.Parameters.AddWithValue("@proposedBy", (int)p.ProposedBy);
        cmd.Parameters.AddWithValue("@proposedAt", p.ProposedAt.ToString("O"));
        cmd.Parameters.AddWithValue("@offeredStartDate", p.OfferedStartDate.ToString("O"));
        cmd.Parameters.AddWithValue("@offeredEndDate", p.OfferedEndDate.ToString("O"));
        cmd.Parameters.AddWithValue("@offeredSalary", (double)p.OfferedSalaryPerYear);
        cmd.Parameters.AddWithValue("@offeredClausesJson", p.OfferedClausesJson);
        cmd.Parameters.AddWithValue("@response", (int)p.Response);
        cmd.Parameters.AddWithValue("@notes", (object?)p.Notes ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static async Task DeleteProposalsAsync(SqliteConnection connection, SqliteTransaction tx, Guid negotiationId, CancellationToken ct)
    {
        const string sql = "DELETE FROM negotiation_proposals WHERE negotiation_id = @negotiationId";
        await using var cmd = new SqliteCommand(sql, connection, tx);
        cmd.Parameters.AddWithValue("@negotiationId", negotiationId.ToString());
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static Negotiation ReadNegotiation(SqliteDataReader r) =>
        new(Guid.Parse(r.GetString(0)),
            Guid.Parse(r.GetString(1)),
            r.GetInt32(2),
            r.GetString(3),
            r.GetString(4),
            (NegotiationStatus)r.GetInt32(5),
            DateTime.Parse(r.GetString(6)),
            DateTime.Parse(r.GetString(7)));

    private static NegotiationProposal ReadProposal(SqliteDataReader r) =>
        new(Guid.Parse(r.GetString(0)),
            Guid.Parse(r.GetString(1)),
            (ClauseParty)r.GetInt32(2),
            DateTime.Parse(r.GetString(3)),
            DateOnly.Parse(r.GetString(4)),
            DateOnly.Parse(r.GetString(5)),
            (decimal)r.GetDouble(6),
            r.GetString(7),
            (ProposalResponse)r.GetInt32(8),
            r.IsDBNull(9) ? null : r.GetString(9));
}
