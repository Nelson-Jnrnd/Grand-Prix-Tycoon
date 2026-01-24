using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Infrastructure.Contracts.Json;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GrandPrixTycoon.Infrastructure.Contracts
{
    public sealed class JsonContractRepository : IContractRepository
    {
        private readonly IContractStore _store;
        private readonly SemaphoreSlim _lock = new(1, 1);
        private readonly JsonSerializerOptions _options;

        public JsonContractRepository(IContractStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));

            _options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            };
            _options.Converters.Add(new JsonStringEnumConverter());
        }

        public async Task AddAsync(Contract contract, CancellationToken ct = default)
        {
            if (contract is null) throw new ArgumentNullException(nameof(contract));
            await _lock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var doc = await ReadAsync(ct).ConfigureAwait(false);
                if (doc.Contracts.Any(c => c.Id == contract.Id))
                    throw new InvalidOperationException($"Contract with id {contract.Id} already exists.");

                doc.Contracts.Add(MapToRecord(contract));
                await WriteAsync(doc, ct).ConfigureAwait(false);
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task<IReadOnlyList<Contract>> GetAllAsync(CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var doc = await ReadAsync(ct).ConfigureAwait(false);
                return doc.Contracts.Select(MapToDomain).ToList();
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task<Contract?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var doc = await ReadAsync(ct).ConfigureAwait(false);
                var record = doc.Contracts.FirstOrDefault(c => c.Id == id);
                return record is null ? null : MapToDomain(record);
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task UpdateAsync(Contract contract, CancellationToken ct = default)
        {
            if (contract is null) throw new ArgumentNullException(nameof(contract));

            await _lock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var doc = await ReadAsync(ct).ConfigureAwait(false);
                var index = doc.Contracts.FindIndex(c => c.Id == contract.Id);
                if (index < 0)
                    throw new InvalidOperationException($"Contract with id {contract.Id} not found.");

                doc.Contracts[index] = MapToRecord(contract);
                await WriteAsync(doc, ct).ConfigureAwait(false);
            }
            finally
            {
                _lock.Release();
            }
        }

        private async Task<ContractDocument> ReadAsync(CancellationToken ct)
        {
            await _store.EnsureInitializedAsync(ct).ConfigureAwait(false);
            await using var stream = await _store.OpenReadAsync(ct).ConfigureAwait(false);
            var doc = await JsonSerializer.DeserializeAsync<ContractDocument>(stream, _options, ct).ConfigureAwait(false);
            return doc ?? new ContractDocument();
        }

        private async Task WriteAsync(ContractDocument document, CancellationToken ct)
        {
            await using var stream = await _store.OpenWriteAsync(ct).ConfigureAwait(false);
            await JsonSerializer.SerializeAsync(stream, document, _options, ct).ConfigureAwait(false);
        }

        private static ContractRecord MapToRecord(Contract contract)
        {
            return new ContractRecord
            {
                Id = contract.Id,
                StartDate = contract.StartDate,
                EndDate = contract.EndDate,
                SalaryPerYear = contract.SalaryPerYear,
                PartyA = contract.PartyA,
                PartyB = contract.PartyB,
                ExitClauses = contract.ExitClauses.Select(MapToRecord).ToList()
            };
        }

        private static ExitClauseRecord MapToRecord(ExitClause exitClause)
        {
            return new ExitClauseRecord
            {
                Id = exitClause.Id,
                Name = exitClause.Name,
                InvokedBy = exitClause.InvokedBy,
                NoticePeriodMonths = exitClause.NoticePeriodMonths,
                Condition = new ConditionRecord { Type = nameof(AlwaysTrueCondition) }
            };
        }

        private static Contract MapToDomain(ContractRecord record)
        {
            var contract = new Contract(record.Id, record.StartDate, record.EndDate, record.SalaryPerYear, record.PartyA, record.PartyB);
            foreach (var clause in record.ExitClauses ?? Enumerable.Empty<ExitClauseRecord>())
            {
                var condition = MapCondition(clause.Condition);
                var exitClause = new ExitClause(
                    clause.Id == Guid.Empty ? Guid.NewGuid() : clause.Id,
                    clause.Name ?? string.Empty,
                    clause.InvokedBy,
                    condition,
                    clause.NoticePeriodMonths);
                //contract.AddExitClause(exitClause);
            }
            return contract;
        }

        private static Condition MapCondition(ConditionRecord? conditionRecord)
        {
            if (conditionRecord?.Type == nameof(AlwaysTrueCondition))
                return new AlwaysTrueCondition();

            // default to AlwaysTrue to keep compatibility with minimal scope
            return new AlwaysTrueCondition();
        }
    }
}
