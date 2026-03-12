using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game;

public sealed record AdvanceWarning(
    string Title,
    string Message,
    string Severity);

public sealed record FinanceAdvanceSummary(
    decimal TreasuryBefore,
    string TreasuryBeforeDisplay,
    decimal TreasuryAfter,
    string TreasuryAfterDisplay,
    decimal NetChange,
    string NetChangeDisplay,
    FinancialHealth PlayerFinancialHealth,
    bool RestrictsDiscretionarySpending,
    bool OperationsFailed,
    string? RestrictionReason,
    IReadOnlyList<FinanceAdvanceItem> Items);

public sealed record FinanceAdvanceItem(
    string Label,
    string Category,
    decimal Amount,
    string AmountDisplay,
    bool Mandatory);

public sealed record CompletedProjectAdvanceItem(
    Guid ProjectId,
    string Name,
    string Status,
    DateOnly CompletionDate,
    int? ActualGain);

public sealed record ContractAdvanceAlert(
    Guid ContractId,
    string PersonName,
    string Role,
    DateOnly EffectiveDate,
    string Message,
    bool Expired);

public sealed record ProcessedCheckpoint(
    TimeCheckpoint Checkpoint,
    string Summary);

public interface IFinanceTimeProcessor
{
    Task<FinanceAdvanceSummary> ProcessCheckpointAsync(
        Guid gameId,
        DateOnly previousDate,
        TimeCheckpoint checkpoint,
        CancellationToken ct = default);
}

public interface IDevelopmentTimeProcessor
{
    Task<IReadOnlyList<CompletedProjectAdvanceItem>> ProcessCheckpointAsync(
        Guid gameId,
        DateOnly previousDate,
        TimeCheckpoint checkpoint,
        CancellationToken ct = default);
}

public interface IContractTimeProcessor
{
    Task<IReadOnlyList<ContractAdvanceAlert>> ProcessCheckpointAsync(
        Guid gameId,
        DateOnly previousDate,
        TimeCheckpoint checkpoint,
        CancellationToken ct = default);
}

public interface ISeasonTransitionService
{
    Task<IReadOnlyList<AdvanceWarning>> ProcessSeasonEndAsync(
        Guid gameId,
        DateOnly checkpointDate,
        CancellationToken ct = default);
}
