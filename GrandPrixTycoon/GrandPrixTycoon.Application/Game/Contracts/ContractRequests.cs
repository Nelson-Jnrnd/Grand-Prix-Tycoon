using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Game.Contracts
{
    public sealed record RenewContractRequest(
        Guid ContractId,
        DateOnly NewEndDate,
        decimal NewSalaryPerYear);

    public sealed record AddExitClauseToContractRequest(
        string Name,
        ClauseParty InvokedBy,
        int NoticePeriodMonths,
        bool IsAlwaysTrue = true,
        PerformanceConditionData? PerformanceData = null);

    public sealed record AddBonusClauseToContractRequest(
        string Name,
        ClauseParty InvokedBy,
        decimal Amount,
        bool IsAlwaysTrue = true,
        PerformanceConditionData? PerformanceData = null);

    public sealed record PerformanceConditionData(
        PerformanceMetric Metric,
        SessionType SessionType,
        AggregationType AggregationType,
        ComparisonOperator Operator,
        double TargetValue,
        TimeScope TimeScope,
        int? LastNWeekends = null);
}
