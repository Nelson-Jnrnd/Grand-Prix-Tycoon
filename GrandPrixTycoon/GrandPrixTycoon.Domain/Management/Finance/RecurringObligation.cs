namespace GrandPrixTycoon.Domain.Management.Finance;

public sealed class RecurringObligation
{
    public Guid Id { get; }
    public int TeamId { get; }
    public string Name { get; }
    public decimal MonthlyAmount { get; }
    public TransactionCategory Category { get; }
    public DateOnly StartDate { get; }
    public DateOnly? EndDate { get; }
    public string? ReferenceId { get; }
    public bool IsActive { get; private set; }

    public RecurringObligation(
        Guid id,
        int teamId,
        string name,
        decimal monthlyAmount,
        TransactionCategory category,
        DateOnly startDate,
        DateOnly? endDate = null,
        string? referenceId = null,
        bool isActive = true)
    {
        Id = id;
        TeamId = teamId;
        Name = name ?? throw new ArgumentNullException(nameof(name));
        MonthlyAmount = monthlyAmount;
        Category = category;
        StartDate = startDate;
        EndDate = endDate;
        ReferenceId = string.IsNullOrWhiteSpace(referenceId) ? null : referenceId.Trim();
        IsActive = isActive;
    }

    public bool IsIncome => MonthlyAmount > 0;

    public bool IsActiveOn(DateOnly date)
    {
        if (!IsActive)
            return false;

        if (date < StartDate)
            return false;

        return EndDate is null || date <= EndDate.Value;
    }

    public void Deactivate() => IsActive = false;
}
