namespace GrandPrixTycoon.Application.Game;

public enum TimeProgressionWorkflowStatus
{
    InProgress = 0,
    Failed = 1,
    Completed = 2
}

public enum TimeProgressionWorkflowFailureDisposition
{
    RetrySafe = 0,
    ManualRecoveryRequired = 1,
    SaveFailed = 2
}

public enum TimeProgressionWorkflowStage
{
    LoadingPrerequisites = 0,
    ProcessingCheckpoints = 1,
    PersistingSession = 2,
    Completed = 3
}

public sealed record TimeProgressionWorkflowState(
    string WorkflowKey,
    string WorkflowType,
    DateOnly PreviousDate,
    DateOnly TargetDate,
    string TargetCheckpointType,
    string TargetDisplayName,
    int? Round,
    int? RaceId,
    TimeProgressionWorkflowStatus Status,
    TimeProgressionWorkflowStage Stage,
    TimeProgressionWorkflowFailureDisposition FailureDisposition,
    string? FailureMessage,
    int ProcessedCheckpointCount,
    string? CompletedResultJson,
    DateTimeOffset? UpdatedAt);

public interface ITimeProgressionWorkflowRepository
{
    Task<TimeProgressionWorkflowState?> GetAsync(Guid gameId, string workflowKey, CancellationToken ct = default);

    Task UpsertAsync(Guid gameId, TimeProgressionWorkflowState state, CancellationToken ct = default);
}
