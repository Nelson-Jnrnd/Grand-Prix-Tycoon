using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Domain.Management.Contracts;
using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace GrandPrixTycoon.Infrastructure.Contracts
{
    public sealed class SqliteContractRepository : IContractRepository
    {
        private readonly SqliteGameStateDatabase _db;

        public SqliteContractRepository(SqliteGameStateDatabase db)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
        }

        public async Task<Contract?> GetByIdAsync(Guid gameId, Guid contractId, CancellationToken ct = default)
        {
            await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
            await using var connection = OpenConnection(gameId);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var contract = await QueryContractAsync(connection, contractId, ct).ConfigureAwait(false);
            if (contract is null) return null;

            await LoadClausesAsync(connection, contract, ct).ConfigureAwait(false);
            return contract;
        }

        public async Task<IReadOnlyList<Contract>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default)
        {
            await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
            await using var connection = OpenConnection(gameId);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var contracts = await QueryContractsByTeamAsync(connection, teamId, ct).ConfigureAwait(false);
            foreach (var c in contracts)
                await LoadClausesAsync(connection, c, ct).ConfigureAwait(false);
            return contracts;
        }

        public async Task<IReadOnlyList<Contract>> GetAllAsync(Guid gameId, CancellationToken ct = default)
        {
            await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
            await using var connection = OpenConnection(gameId);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            var contracts = await QueryAllContractsAsync(connection, ct).ConfigureAwait(false);
            foreach (var c in contracts)
                await LoadClausesAsync(connection, c, ct).ConfigureAwait(false);
            return contracts;
        }

        public async Task AddAsync(Guid gameId, Contract contract, CancellationToken ct = default)
        {
            if (contract is null) throw new ArgumentNullException(nameof(contract));
            await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
            await using var connection = OpenConnection(gameId);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            using var tx = connection.BeginTransaction();
            await InsertContractAsync(connection, tx, contract, ct).ConfigureAwait(false);
            await InsertClausesAsync(connection, tx, contract, ct).ConfigureAwait(false);
            tx.Commit();
        }

        public async Task UpdateAsync(Guid gameId, Contract contract, CancellationToken ct = default)
        {
            if (contract is null) throw new ArgumentNullException(nameof(contract));
            await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
            await using var connection = OpenConnection(gameId);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            using var tx = connection.BeginTransaction();
            await UpdateContractRowAsync(connection, tx, contract, ct).ConfigureAwait(false);
            await DeleteClausesAsync(connection, tx, contract.Id, ct).ConfigureAwait(false);
            await InsertClausesAsync(connection, tx, contract, ct).ConfigureAwait(false);
            tx.Commit();
        }

        public async Task DeleteAsync(Guid gameId, Guid contractId, CancellationToken ct = default)
        {
            await _db.EnsureCreatedAsync(gameId, ct).ConfigureAwait(false);
            await using var connection = OpenConnection(gameId);
            await connection.OpenAsync(ct).ConfigureAwait(false);

            const string sql = "DELETE FROM contracts WHERE id = @id";
            await using var cmd = new SqliteCommand(sql, connection);
            cmd.Parameters.AddWithValue("@id", contractId.ToString());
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

        private static async Task<Contract?> QueryContractAsync(SqliteConnection conn, Guid contractId, CancellationToken ct)
        {
            const string sql = @"
                SELECT id, team_id, team_name, person_page_id, person_name, role, start_date, end_date, salary_per_year
                FROM contracts WHERE id = @id";
            await using var cmd = new SqliteCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", contractId.ToString());
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await reader.ReadAsync(ct).ConfigureAwait(false)) return null;
            return ReadContract(reader);
        }

        private static async Task<List<Contract>> QueryContractsByTeamAsync(SqliteConnection conn, int teamId, CancellationToken ct)
        {
            const string sql = @"
                SELECT id, team_id, team_name, person_page_id, person_name, role, start_date, end_date, salary_per_year
                FROM contracts WHERE team_id = @teamId";
            await using var cmd = new SqliteCommand(sql, conn);
            cmd.Parameters.AddWithValue("@teamId", teamId);
            return await ReadContractsAsync(cmd, ct).ConfigureAwait(false);
        }

        private static async Task<List<Contract>> QueryAllContractsAsync(SqliteConnection conn, CancellationToken ct)
        {
            const string sql = @"
                SELECT id, team_id, team_name, person_page_id, person_name, role, start_date, end_date, salary_per_year
                FROM contracts";
            await using var cmd = new SqliteCommand(sql, conn);
            return await ReadContractsAsync(cmd, ct).ConfigureAwait(false);
        }

        private static async Task<List<Contract>> ReadContractsAsync(SqliteCommand cmd, CancellationToken ct)
        {
            var result = new List<Contract>();
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
                result.Add(ReadContract(reader));
            return result;
        }

        private static Contract ReadContract(SqliteDataReader reader)
        {
            var id = Guid.Parse(reader.GetString(0));
            var teamId = reader.GetInt32(1);
            var teamName = reader.GetString(2);
            long? personPageId = reader.IsDBNull(3) ? null : reader.GetInt64(3);
            var personName = reader.GetString(4);
            var role = reader.GetString(5);
            var startDate = DateOnly.Parse(reader.GetString(6));
            var endDate = DateOnly.Parse(reader.GetString(7));
            var salary = (decimal)reader.GetDouble(8);
            return new Contract(id, teamId, teamName, personPageId, personName, role, startDate, endDate, salary);
        }

        private static async Task LoadClausesAsync(SqliteConnection conn, Contract contract, CancellationToken ct)
        {
            await LoadExitClausesAsync(conn, contract, ct).ConfigureAwait(false);
            await LoadBonusClausesAsync(conn, contract, ct).ConfigureAwait(false);
            await LoadExtensionClauseAsync(conn, contract, ct).ConfigureAwait(false);
        }

        private static async Task LoadExitClausesAsync(SqliteConnection conn, Contract contract, CancellationToken ct)
        {
            const string sql = @"
                SELECT id, name, invoked_by, notice_period_months, condition_type, condition_json
                FROM exit_clauses WHERE contract_id = @cid";
            await using var cmd = new SqliteCommand(sql, conn);
            cmd.Parameters.AddWithValue("@cid", contract.Id.ToString());
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var id = Guid.Parse(reader.GetString(0));
                var name = reader.GetString(1);
                var invokedBy = (ClauseParty)reader.GetInt32(2);
                var noticePeriod = reader.GetInt32(3);
                var condType = reader.GetString(4);
                var condJson = reader.GetString(5);
                var condition = DeserializeCondition(condType, condJson);
                contract.LoadExitClause(new ExitClause(id, name, invokedBy, condition, noticePeriod));
            }
        }

        private static async Task LoadBonusClausesAsync(SqliteConnection conn, Contract contract, CancellationToken ct)
        {
            const string sql = @"
                SELECT id, name, invoked_by, amount, condition_type, condition_json
                FROM bonus_clauses WHERE contract_id = @cid";
            await using var cmd = new SqliteCommand(sql, conn);
            cmd.Parameters.AddWithValue("@cid", contract.Id.ToString());
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var id = Guid.Parse(reader.GetString(0));
                var name = reader.GetString(1);
                var invokedBy = (ClauseParty)reader.GetInt32(2);
                var amount = (decimal)reader.GetDouble(3);
                var condType = reader.GetString(4);
                var condJson = reader.GetString(5);
                var condition = DeserializeCondition(condType, condJson);
                contract.LoadBonusClause(new BonusClause(id, name, invokedBy, condition, amount));
            }
        }

        private static async Task LoadExtensionClauseAsync(SqliteConnection conn, Contract contract, CancellationToken ct)
        {
            const string sql = @"
                SELECT id, name, invoked_by, extended_end_date, option_type, condition_type, condition_json
                FROM extension_clauses WHERE contract_id = @cid LIMIT 1";
            await using var cmd = new SqliteCommand(sql, conn);
            cmd.Parameters.AddWithValue("@cid", contract.Id.ToString());
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await reader.ReadAsync(ct).ConfigureAwait(false)) return;

            var id = Guid.Parse(reader.GetString(0));
            var name = reader.GetString(1);
            var invokedBy = (ClauseParty)reader.GetInt32(2);
            var extEndDate = DateOnly.Parse(reader.GetString(3));
            var optionType = (OptionType)reader.GetInt32(4);
            var condType = reader.GetString(5);
            var condJson = reader.GetString(6);
            var condition = DeserializeCondition(condType, condJson);
            contract.LoadExtensionClause(new ExtensionClause(id, name, invokedBy, condition, extEndDate, optionType));
        }

        private static async Task InsertContractAsync(SqliteConnection conn, SqliteTransaction tx, Contract contract, CancellationToken ct)
        {
            const string sql = @"
                INSERT INTO contracts (id, team_id, team_name, person_page_id, person_name, role, start_date, end_date, salary_per_year)
                VALUES (@id, @teamId, @teamName, @personPageId, @personName, @role, @startDate, @endDate, @salary)";
            await using var cmd = new SqliteCommand(sql, conn, tx);
            BindContractParams(cmd, contract);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        private static async Task UpdateContractRowAsync(SqliteConnection conn, SqliteTransaction tx, Contract contract, CancellationToken ct)
        {
            const string sql = @"
                UPDATE contracts SET team_id=@teamId, team_name=@teamName, person_page_id=@personPageId,
                    person_name=@personName, role=@role, start_date=@startDate, end_date=@endDate,
                    salary_per_year=@salary
                WHERE id = @id";
            await using var cmd = new SqliteCommand(sql, conn, tx);
            BindContractParams(cmd, contract);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        private static void BindContractParams(SqliteCommand cmd, Contract contract)
        {
            cmd.Parameters.AddWithValue("@id", contract.Id.ToString());
            cmd.Parameters.AddWithValue("@teamId", contract.TeamId);
            cmd.Parameters.AddWithValue("@teamName", contract.TeamName);
            cmd.Parameters.AddWithValue("@personPageId", contract.PersonPageId.HasValue ? contract.PersonPageId.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@personName", contract.PersonName);
            cmd.Parameters.AddWithValue("@role", contract.Role);
            cmd.Parameters.AddWithValue("@startDate", contract.StartDate.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue("@endDate", contract.EndDate.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue("@salary", (double)contract.SalaryPerYear);
        }

        private static async Task InsertClausesAsync(SqliteConnection conn, SqliteTransaction tx, Contract contract, CancellationToken ct)
        {
            foreach (var clause in contract.ExitClauses)
                await InsertExitClauseAsync(conn, tx, contract.Id, clause, ct).ConfigureAwait(false);

            foreach (var clause in contract.BonusClauses)
                await InsertBonusClauseAsync(conn, tx, contract.Id, clause, ct).ConfigureAwait(false);

            if (contract.ExtensionClause is not null)
                await InsertExtensionClauseAsync(conn, tx, contract.Id, contract.ExtensionClause, ct).ConfigureAwait(false);
        }

        private static async Task InsertExitClauseAsync(SqliteConnection conn, SqliteTransaction tx, Guid contractId, ExitClause clause, CancellationToken ct)
        {
            const string sql = @"
                INSERT INTO exit_clauses (id, contract_id, name, invoked_by, notice_period_months, condition_type, condition_json)
                VALUES (@id, @cid, @name, @invokedBy, @notice, @condType, @condJson)";
            await using var cmd = new SqliteCommand(sql, conn, tx);
            var (condType, condJson) = SerializeCondition(clause.Condition);
            cmd.Parameters.AddWithValue("@id", clause.Id.ToString());
            cmd.Parameters.AddWithValue("@cid", contractId.ToString());
            cmd.Parameters.AddWithValue("@name", clause.Name);
            cmd.Parameters.AddWithValue("@invokedBy", (int)clause.InvokedBy);
            cmd.Parameters.AddWithValue("@notice", clause.NoticePeriodMonths);
            cmd.Parameters.AddWithValue("@condType", condType);
            cmd.Parameters.AddWithValue("@condJson", condJson);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        private static async Task InsertBonusClauseAsync(SqliteConnection conn, SqliteTransaction tx, Guid contractId, BonusClause clause, CancellationToken ct)
        {
            const string sql = @"
                INSERT INTO bonus_clauses (id, contract_id, name, invoked_by, amount, condition_type, condition_json)
                VALUES (@id, @cid, @name, @invokedBy, @amount, @condType, @condJson)";
            await using var cmd = new SqliteCommand(sql, conn, tx);
            var (condType, condJson) = SerializeCondition(clause.Condition);
            cmd.Parameters.AddWithValue("@id", clause.Id.ToString());
            cmd.Parameters.AddWithValue("@cid", contractId.ToString());
            cmd.Parameters.AddWithValue("@name", clause.Name);
            cmd.Parameters.AddWithValue("@invokedBy", (int)clause.InvokedBy);
            cmd.Parameters.AddWithValue("@amount", (double)clause.Amount);
            cmd.Parameters.AddWithValue("@condType", condType);
            cmd.Parameters.AddWithValue("@condJson", condJson);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        private static async Task InsertExtensionClauseAsync(SqliteConnection conn, SqliteTransaction tx, Guid contractId, ExtensionClause clause, CancellationToken ct)
        {
            const string sql = @"
                INSERT INTO extension_clauses (id, contract_id, name, invoked_by, extended_end_date, option_type, condition_type, condition_json)
                VALUES (@id, @cid, @name, @invokedBy, @endDate, @optType, @condType, @condJson)";
            await using var cmd = new SqliteCommand(sql, conn, tx);
            var (condType, condJson) = SerializeCondition(clause.Condition);
            cmd.Parameters.AddWithValue("@id", clause.Id.ToString());
            cmd.Parameters.AddWithValue("@cid", contractId.ToString());
            cmd.Parameters.AddWithValue("@name", clause.Name);
            cmd.Parameters.AddWithValue("@invokedBy", (int)clause.InvokedBy);
            cmd.Parameters.AddWithValue("@endDate", clause.ExtendedEndDate.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue("@optType", (int)clause.OptionType);
            cmd.Parameters.AddWithValue("@condType", condType);
            cmd.Parameters.AddWithValue("@condJson", condJson);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        private static async Task DeleteClausesAsync(SqliteConnection conn, SqliteTransaction tx, Guid contractId, CancellationToken ct)
        {
            var idStr = contractId.ToString();
            foreach (var table in new[] { "exit_clauses", "bonus_clauses", "extension_clauses" })
            {
                var sql = $"DELETE FROM {table} WHERE contract_id = @cid";
                await using var cmd = new SqliteCommand(sql, conn, tx);
                cmd.Parameters.AddWithValue("@cid", idStr);
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        private static (string type, string json) SerializeCondition(Condition condition)
        {
            if (condition is AlwaysTrueCondition)
                return ("AlwaysTrue", "{}");

            if (condition is PerformanceCondition p)
            {
                var obj = new
                {
                    metric = (int)p.Metric,
                    sessionType = (int)p.SessionType,
                    aggregationType = (int)p.AggregationType,
                    @operator = (int)p.Operator,
                    targetValue = p.TargetValue,
                    timeScope = (int)p.TimeScope,
                    lastNWeekends = p.LastNWeekends
                };
                return ("Performance", JsonSerializer.Serialize(obj));
            }

            return ("AlwaysTrue", "{}");
        }

        private static Condition DeserializeCondition(string type, string json)
        {
            if (type == "Performance")
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                return new PerformanceCondition(
                    (PerformanceMetric)root.GetProperty("metric").GetInt32(),
                    (SessionType)root.GetProperty("sessionType").GetInt32(),
                    (AggregationType)root.GetProperty("aggregationType").GetInt32(),
                    (ComparisonOperator)root.GetProperty("operator").GetInt32(),
                    root.GetProperty("targetValue").GetDouble(),
                    (TimeScope)root.GetProperty("timeScope").GetInt32(),
                    root.TryGetProperty("lastNWeekends", out var lnw) && lnw.ValueKind != JsonValueKind.Null
                        ? lnw.GetInt32()
                        : null);
            }

            return new AlwaysTrueCondition();
        }
    }
}
