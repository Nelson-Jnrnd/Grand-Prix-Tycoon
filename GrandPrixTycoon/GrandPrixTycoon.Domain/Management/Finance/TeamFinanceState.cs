namespace GrandPrixTycoon.Domain.Management.Finance;

public sealed class TeamFinanceState
{
    public int TeamId { get; }
    public decimal Treasury { get; private set; }
    public decimal SeasonBudget { get; }
    public int LastProcessedMonth { get; private set; }

    public TeamFinanceState(int teamId, decimal treasury, decimal seasonBudget, int lastProcessedMonth)
    {
        TeamId = teamId;
        Treasury = treasury;
        SeasonBudget = seasonBudget;
        LastProcessedMonth = lastProcessedMonth;
    }

    public void ApplyTransaction(decimal amount)
    {
        Treasury += amount;
    }

    public void MarkMonthProcessed(int month)
    {
        if (month <= LastProcessedMonth)
            throw new ArgumentException($"Month {month} already processed (last: {LastProcessedMonth}).", nameof(month));

        LastProcessedMonth = month;
    }

    public decimal BudgetRemainingPercent =>
        SeasonBudget > 0 ? Math.Clamp(Treasury / SeasonBudget * 100m, 0m, 100m) : 0m;

    public FinancialHealth Health => Treasury switch
    {
        <= 0 => FinancialHealth.Failed,
        _ when BudgetRemainingPercent < 10 => FinancialHealth.Critical,
        _ when BudgetRemainingPercent < 25 => FinancialHealth.Warning,
        _ => FinancialHealth.Healthy
    };
}
