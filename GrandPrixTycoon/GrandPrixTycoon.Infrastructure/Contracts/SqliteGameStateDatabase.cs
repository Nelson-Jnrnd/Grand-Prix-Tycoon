using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Infrastructure.Contracts
{
    public sealed class SqliteGameStateDatabase
    {
        private readonly string _baseDirectory;
        private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

        public SqliteGameStateDatabase(string baseDirectory)
        {
            _baseDirectory = baseDirectory ?? throw new ArgumentNullException(nameof(baseDirectory));
        }

        public string GetDatabasePath(Guid gameId) =>
            Path.Combine(_baseDirectory, $"game_{gameId:N}.sqlite");

        public async Task EnsureCreatedAsync(Guid gameId, CancellationToken ct = default)
        {
            var semaphore = _locks.GetOrAdd(gameId, _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var path = GetDatabasePath(gameId);
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                var cs = new SqliteConnectionStringBuilder
                {
                    DataSource = path,
                    Mode = SqliteOpenMode.ReadWriteCreate
                }.ToString();

                await using var connection = new SqliteConnection(cs);
                await connection.OpenAsync(ct).ConfigureAwait(false);
                await CreateTablesAsync(connection, ct).ConfigureAwait(false);
            }
            finally
            {
                semaphore.Release();
            }
        }

        private static async Task CreateTablesAsync(SqliteConnection connection, CancellationToken ct)
        {
            const string ddl = @"
PRAGMA journal_mode = WAL;
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS contracts (
    id TEXT PRIMARY KEY,
    team_id INTEGER NOT NULL,
    team_name TEXT NOT NULL,
    person_page_id INTEGER,
    person_name TEXT NOT NULL,
    role TEXT NOT NULL,
    start_date TEXT NOT NULL,
    end_date TEXT NOT NULL,
    salary_per_year REAL NOT NULL
);

CREATE TABLE IF NOT EXISTS exit_clauses (
    id TEXT PRIMARY KEY,
    contract_id TEXT NOT NULL REFERENCES contracts(id) ON DELETE CASCADE,
    name TEXT NOT NULL,
    invoked_by INTEGER NOT NULL,
    notice_period_months INTEGER NOT NULL,
    condition_type TEXT NOT NULL,
    condition_json TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS bonus_clauses (
    id TEXT PRIMARY KEY,
    contract_id TEXT NOT NULL REFERENCES contracts(id) ON DELETE CASCADE,
    name TEXT NOT NULL,
    invoked_by INTEGER NOT NULL,
    amount REAL NOT NULL,
    condition_type TEXT NOT NULL,
    condition_json TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS extension_clauses (
    id TEXT PRIMARY KEY,
    contract_id TEXT NOT NULL REFERENCES contracts(id) ON DELETE CASCADE,
    name TEXT NOT NULL,
    invoked_by INTEGER NOT NULL,
    extended_end_date TEXT NOT NULL,
    option_type INTEGER NOT NULL,
    condition_type TEXT NOT NULL,
    condition_json TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS negotiations (
    id TEXT PRIMARY KEY,
    contract_id TEXT NOT NULL,
    team_id INTEGER NOT NULL,
    person_name TEXT NOT NULL,
    role TEXT NOT NULL,
    status INTEGER NOT NULL,
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS negotiation_proposals (
    id TEXT PRIMARY KEY,
    negotiation_id TEXT NOT NULL REFERENCES negotiations(id) ON DELETE CASCADE,
    proposed_by INTEGER NOT NULL,
    proposed_at TEXT NOT NULL,
    offered_start_date TEXT NOT NULL,
    offered_end_date TEXT NOT NULL,
    offered_salary REAL NOT NULL,
    offered_clauses_json TEXT NOT NULL,
    response INTEGER NOT NULL,
    notes TEXT
);

CREATE TABLE IF NOT EXISTS inbox_items (
    id TEXT PRIMARY KEY,
    team_id INTEGER NOT NULL,
    title TEXT NOT NULL,
    body TEXT NOT NULL,
    severity INTEGER NOT NULL,
    deep_link TEXT,
    created_at TEXT NOT NULL,
    is_read INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS championship_completed_races (
    round INTEGER PRIMARY KEY,
    race_id INTEGER NOT NULL,
    race_name TEXT NOT NULL,
    completed_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS championship_driver_results (
    round INTEGER NOT NULL REFERENCES championship_completed_races(round) ON DELETE CASCADE,
    driver_page_id INTEGER,
    driver_name TEXT NOT NULL,
    team_id INTEGER,
    team_name TEXT NOT NULL,
    finish_position INTEGER NOT NULL,
    points_awarded REAL NOT NULL,
    is_classified INTEGER NOT NULL,
    PRIMARY KEY (round, driver_name)
);

CREATE TABLE IF NOT EXISTS championship_season_state (
    season_id INTEGER PRIMARY KEY,
    total_rounds INTEGER NOT NULL,
    current_round INTEGER NOT NULL,
    completed_rounds INTEGER NOT NULL,
    status INTEGER NOT NULL,
    finalized_at TEXT,
    last_applied_round INTEGER,
    last_race_id INTEGER,
    last_race_name TEXT,
    last_applied_at TEXT
);

CREATE TABLE IF NOT EXISTS championship_official_rounds (
    round INTEGER PRIMARY KEY,
    season_id INTEGER NOT NULL,
    race_id INTEGER NOT NULL,
    race_name TEXT NOT NULL,
    result_status INTEGER NOT NULL,
    result_version INTEGER NOT NULL,
    source TEXT NOT NULL,
    applied_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS championship_official_driver_results (
    round INTEGER NOT NULL REFERENCES championship_official_rounds(round) ON DELETE CASCADE,
    driver_page_id INTEGER,
    driver_name TEXT NOT NULL,
    team_id INTEGER,
    team_name TEXT NOT NULL,
    finish_position INTEGER NOT NULL,
    points_awarded REAL NOT NULL,
    is_classified INTEGER NOT NULL,
    PRIMARY KEY (round, driver_name, team_name)
);

CREATE TABLE IF NOT EXISTS championship_official_team_results (
    round INTEGER NOT NULL REFERENCES championship_official_rounds(round) ON DELETE CASCADE,
    team_id INTEGER,
    team_name TEXT NOT NULL,
    championship_position INTEGER NOT NULL,
    points_awarded REAL NOT NULL,
    PRIMARY KEY (round, team_name)
);

CREATE TABLE IF NOT EXISTS finance_state (
    team_id INTEGER PRIMARY KEY,
    treasury REAL NOT NULL,
    season_budget REAL NOT NULL,
    last_processed_month INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS finance_transactions (
    id TEXT PRIMARY KEY,
    team_id INTEGER NOT NULL,
    date TEXT NOT NULL,
    amount REAL NOT NULL,
    category INTEGER NOT NULL,
    description TEXT NOT NULL,
    reference_id TEXT
);

CREATE INDEX IF NOT EXISTS idx_finance_transactions_team_date
    ON finance_transactions(team_id, date DESC);

CREATE INDEX IF NOT EXISTS idx_finance_transactions_reference
    ON finance_transactions(team_id, category, reference_id);

CREATE TABLE IF NOT EXISTS finance_obligations (
    id TEXT PRIMARY KEY,
    team_id INTEGER NOT NULL,
    name TEXT NOT NULL,
    monthly_amount REAL NOT NULL,
    category INTEGER NOT NULL,
    start_date TEXT NOT NULL,
    end_date TEXT,
    reference_id TEXT,
    is_active INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS staff_members (
    id TEXT PRIMARY KEY,
    team_id INTEGER NOT NULL,
    first_name TEXT NOT NULL,
    last_name TEXT NOT NULL,
    date_of_birth TEXT NOT NULL,
    nationality TEXT NOT NULL,
    gender INTEGER NOT NULL,
    role INTEGER NOT NULL,
    core_skills_json TEXT NOT NULL,
    domain_skills_json TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_staff_members_team
    ON staff_members(team_id);

CREATE TABLE IF NOT EXISTS car_parts (
    id TEXT PRIMARY KEY,
    team_id INTEGER NOT NULL,
    category INTEGER NOT NULL,
    version INTEGER NOT NULL,
    name TEXT NOT NULL,
    attribute_contributions_json TEXT NOT NULL,
    reliability_rating INTEGER NOT NULL,
    introduced_date TEXT NOT NULL,
    origin_project_id TEXT
);

CREATE INDEX IF NOT EXISTS idx_car_parts_team
    ON car_parts(team_id);

CREATE TABLE IF NOT EXISTS development_projects (
    id TEXT PRIMARY KEY,
    team_id INTEGER NOT NULL,
    name TEXT NOT NULL,
    target_part_category INTEGER,
    area INTEGER NOT NULL,
    start_date TEXT NOT NULL,
    expected_completion_date TEXT NOT NULL,
    actual_completion_date TEXT,
    estimated_cost REAL NOT NULL,
    actual_cost_so_far REAL NOT NULL,
    expected_gain INTEGER NOT NULL,
    actual_gain INTEGER,
    status INTEGER NOT NULL,
    capacity_cost INTEGER NOT NULL,
    execution_plan_json TEXT,
    outcome_breakdown_json TEXT
);

CREATE INDEX IF NOT EXISTS idx_development_projects_team_status
    ON development_projects(team_id, status);

CREATE TABLE IF NOT EXISTS race_weekend_completions (
    round INTEGER PRIMARY KEY,
    race_id INTEGER NOT NULL,
    race_name TEXT NOT NULL,
    stage INTEGER NOT NULL,
    failure_stage INTEGER NOT NULL,
    failure_message TEXT,
    official_weekend_json TEXT,
    championship_apply_json TEXT,
    finance_effect_json TEXT,
    post_race_advance_json TEXT,
    updated_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS time_progression_workflows (
    workflow_key TEXT PRIMARY KEY,
    workflow_type TEXT NOT NULL,
    previous_date TEXT NOT NULL,
    target_date TEXT NOT NULL,
    target_checkpoint_type TEXT NOT NULL,
    target_display_name TEXT NOT NULL,
    round INTEGER,
    race_id INTEGER,
    status INTEGER NOT NULL,
    stage INTEGER NOT NULL,
    failure_disposition INTEGER NOT NULL,
    failure_message TEXT,
    processed_checkpoint_count INTEGER NOT NULL,
    completed_result_json TEXT,
    updated_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS driver_dynamic_state (
    driver_page_id INTEGER PRIMARY KEY,
    schema_version INTEGER NOT NULL,
    state_json TEXT NOT NULL,
    updated_at TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS driver_observability_state (
    observer_organization_id INTEGER NOT NULL,
    driver_page_id INTEGER NOT NULL,
    driver_name TEXT NOT NULL,
    schema_version INTEGER NOT NULL,
    state_json TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    PRIMARY KEY (observer_organization_id, driver_page_id)
);

CREATE INDEX IF NOT EXISTS idx_driver_observability_state_observer
    ON driver_observability_state(observer_organization_id, updated_at DESC
);";

            await using var cmd = new SqliteCommand(ddl, connection);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

            await EnsureColumnExistsAsync(
                connection,
                "race_weekend_completions",
                "championship_apply_json",
                "TEXT",
                ct).ConfigureAwait(false);

            await EnsureColumnExistsAsync(
                connection,
                "finance_obligations",
                "reference_id",
                "TEXT",
                ct).ConfigureAwait(false);

            await EnsureColumnExistsAsync(
                connection,
                "development_projects",
                "execution_plan_json",
                "TEXT",
                ct).ConfigureAwait(false);

            await EnsureColumnExistsAsync(
                connection,
                "development_projects",
                "outcome_breakdown_json",
                "TEXT",
                ct).ConfigureAwait(false);
        }

        private static async Task EnsureColumnExistsAsync(
            SqliteConnection connection,
            string tableName,
            string columnName,
            string columnDefinition,
            CancellationToken ct)
        {
            await using var pragma = new SqliteCommand($"PRAGMA table_info({tableName})", connection);
            await using var reader = await pragma.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                    return;
            }

            await using var alter = new SqliteCommand(
                $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition}",
                connection);
            await alter.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }
}
