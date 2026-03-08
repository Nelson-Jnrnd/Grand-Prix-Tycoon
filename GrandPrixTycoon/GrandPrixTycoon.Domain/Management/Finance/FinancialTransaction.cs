namespace GrandPrixTycoon.Domain.Management.Finance;

public sealed record FinancialTransaction(
    Guid Id,
    int TeamId,
    DateOnly Date,
    decimal Amount,
    TransactionCategory Category,
    string Description,
    string? ReferenceId = null)
{
    public bool IsIncome => Amount > 0;
}
