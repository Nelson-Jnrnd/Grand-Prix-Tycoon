using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Game.Contracts
{
    public sealed record ContractSummaryVm(
        Guid ContractId,
        string PersonName,
        string Role,
        DateOnly EndDate,
        int DaysUntilExpiry,
        decimal SalaryPerYear,
        int ExitClauseCount,
        int BonusClauseCount,
        bool HasExtensionClause,
        ContractRisk Risk);

    public sealed record ExitClauseVm(
        Guid Id,
        string Name,
        string InvokedByDisplay,
        int NoticePeriodMonths,
        string ConditionSummary);

    public sealed record BonusClauseVm(
        Guid Id,
        string Name,
        string InvokedByDisplay,
        decimal Amount,
        string AmountDisplay,
        string ConditionSummary);

    public sealed record ExtensionClauseVm(
        Guid Id,
        string Name,
        string InvokedByDisplay,
        DateOnly ExtendedEndDate,
        string OptionTypeDisplay,
        string ConditionSummary);

    public sealed record ContractDetailViewModel(
        Guid ContractId,
        string PersonName,
        string Role,
        string TeamName,
        DateOnly StartDate,
        DateOnly EndDate,
        decimal SalaryPerYear,
        int DaysUntilExpiry,
        IReadOnlyList<ExitClauseVm> ExitClauses,
        IReadOnlyList<BonusClauseVm> BonusClauses,
        ExtensionClauseVm? ExtensionClause,
        bool CanRenew,
        bool CanTerminate);

    public sealed record ContractIndexViewModel(
        IReadOnlyList<ContractSummaryVm> EmployeeContracts);
}
