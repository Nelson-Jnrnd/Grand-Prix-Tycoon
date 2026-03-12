using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game.Finance;

public sealed record FinanceSnapshotVm(
    decimal Treasury,
    string TreasuryDisplay,
    FinancialHealth Health,
    decimal MonthlyNetFlow,
    string MonthlyNetFlowDisplay,
    decimal CommittedDevelopmentSpend,
    string CommittedDevelopmentSpendDisplay,
    bool RestrictsDiscretionarySpending,
    bool OperationsFailed,
    string? RestrictionReason);

public sealed record FinancePageViewModel(
    decimal Treasury,
    string TreasuryDisplay,
    decimal SeasonBudget,
    int BudgetSpentPercent,
    FinancialHealth Health,
    decimal MonthlyNetFlow,
    string MonthlyNetDisplay,
    decimal CommittedDevelopmentSpend,
    string CommittedDevelopmentSpendDisplay,
    bool RestrictsDiscretionarySpending,
    bool OperationsFailed,
    string? RestrictionReason,
    IReadOnlyList<TransactionVm> RecentTransactions,
    IReadOnlyList<CategorySummaryVm> CategorySummaries,
    IReadOnlyList<ObligationVm> Obligations);

public sealed record TransactionVm(
    DateOnly Date,
    string Description,
    string AmountDisplay,
    bool IsIncome,
    string Category);

public sealed record CategorySummaryVm(
    string CategoryName,
    decimal Total,
    string TotalDisplay);

public sealed record ObligationVm(
    string Name,
    string MonthlyDisplay,
    bool IsIncome,
    string Category);
