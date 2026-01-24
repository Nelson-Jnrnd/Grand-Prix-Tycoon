using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Infrastructure.Contracts;

namespace GrandPrixTycoon.Infrastructure.Tests.Contracts
{
    public class JsonContractRepositoryTests : IDisposable
    {
        private readonly string _tempFile;
        private readonly IContractRepository _repository;

        public JsonContractRepositoryTests()
        {
            _tempFile = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.json");
            IContractStore store = new FileContractStore(_tempFile, () => SeedJson());
            _repository = new JsonContractRepository(store);
        }

        [Fact]
        public async Task Loads_Seeded_Contract()
        {
            var contracts = await _repository.GetAllAsync();
            Assert.Single(contracts);
            Assert.Single(contracts[0].ExitClauses);
        }

        [Fact]
        public async Task Add_And_Reload()
        {
            var contract = new Contract(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), 2_000_000m, Party.Team, Party.Employee);
            await _repository.AddAsync(contract);

            var fetched = await _repository.GetByIdAsync(contract.Id);
            Assert.NotNull(fetched);

            fetched!.AddExitClause("New exit", Party.Team, new AlwaysTrueCondition(), 2);
            await _repository.UpdateAsync(fetched);

            var reload = await _repository.GetByIdAsync(contract.Id);
            Assert.Equal(1, reload!.ExitClauses.Count);
        }

        private static string SeedJson()
        {
            var contractId = Guid.NewGuid();
            var exitId = Guid.NewGuid();
            return $@"{{
  ""contracts"": [
    {{
      ""id"": ""{contractId}"",
      ""startDate"": ""2025-01-01"",
      ""endDate"": ""2025-12-31"",
      ""salaryPerYear"": 1000000,
      ""partyA"": ""Team"",
      ""partyB"": ""Employee"",
      ""exitClauses"": [
        {{
          ""id"": ""{exitId}"",
          ""name"": ""Seed exit"",
          ""invokedBy"": ""Employee"",
          ""noticePeriodMonths"": 3,
          ""condition"": {{ ""type"": ""AlwaysTrueCondition"" }}
        }}
      ]
    }}
  ]
}}";
        }

        public void Dispose()
        {
            if (File.Exists(_tempFile))
            {
                try { File.Delete(_tempFile); } catch { }
            }
        }
    }
}
