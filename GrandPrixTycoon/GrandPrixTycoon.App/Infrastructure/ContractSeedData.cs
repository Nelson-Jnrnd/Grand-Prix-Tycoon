namespace GrandPrixTycoon.App.Infrastructure
{
    internal static class ContractSeedData
    {
        public static string CreateJson()
        {
            var contractId = Guid.NewGuid();
            var exitClauseId = Guid.NewGuid();
            return $@"{{
  ""contracts"": [
    {{
      ""id"": ""{contractId}"",
      ""startDate"": ""{DateTime.Today:yyyy}-01-01"",
      ""endDate"": ""{DateTime.Today:yyyy}-12-31"",
      ""salaryPerYear"": 1000000,
      ""partyA"": ""Team"",
      ""partyB"": ""Employee"",
      ""exitClauses"": [
        {{
          ""id"": ""{exitClauseId}"",
          ""name"": ""Standard exit"",
          ""invokedBy"": ""Employee"",
          ""noticePeriodMonths"": 3,
          ""condition"": {{ ""type"": ""AlwaysTrueCondition"" }}
        }}
      ]
    }}
  ]
}}";
        }
    }
}
