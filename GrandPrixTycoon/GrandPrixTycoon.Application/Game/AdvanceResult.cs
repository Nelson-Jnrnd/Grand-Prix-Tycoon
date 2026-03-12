using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// The result of advancing time to the next event.
/// </summary>
public sealed record AdvanceResult(
    SeasonEvent Event,
    DateOnly PreviousDate,
    DateOnly NewDate,
    TimeCheckpoint ReachedCheckpoint,
    IReadOnlyList<ProcessedCheckpoint> ProcessedCheckpoints,
    FinanceAdvanceSummary FinanceSummary,
    IReadOnlyList<CompletedProjectAdvanceItem> CompletedProjects,
    IReadOnlyList<ContractAdvanceAlert> ContractAlerts,
    IReadOnlyList<AdvanceWarning> Warnings,
    bool RequiresRaceWeekendNavigation,
    bool RequiresSeasonEndDebrief)
{
    public FinancialHealth PlayerFinancialHealth => FinanceSummary.PlayerFinancialHealth;
}
