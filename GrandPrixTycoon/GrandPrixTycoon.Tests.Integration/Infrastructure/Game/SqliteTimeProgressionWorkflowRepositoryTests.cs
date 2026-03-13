using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Infrastructure.Game;
using GrandPrixTycoon.Tests.Support;

namespace GrandPrixTycoon.Tests.Integration.Infrastructure.Game;

public sealed class SqliteTimeProgressionWorkflowRepositoryTests
{
    [Fact]
    public async Task UpsertAsync_PersistsAndReturnsWorkflowState()
    {
        using var fixture = new TestGameStateDatabase();
        var repository = new SqliteTimeProgressionWorkflowRepository(fixture.Database);
        var gameId = Guid.NewGuid();

        var state = new TimeProgressionWorkflowState(
            WorkflowKey: "advance:2026-01-01:SeasonStart:2026-03-10:-:-",
            WorkflowType: "Advance",
            PreviousDate: new DateOnly(2026, 1, 1),
            TargetDate: new DateOnly(2026, 3, 10),
            TargetCheckpointType: TimeCheckpointType.SeasonStart.ToString(),
            TargetDisplayName: "Season Start",
            Round: null,
            RaceId: null,
            Status: TimeProgressionWorkflowStatus.Failed,
            Stage: TimeProgressionWorkflowStage.ProcessingCheckpoints,
            FailureDisposition: TimeProgressionWorkflowFailureDisposition.ManualRecoveryRequired,
            FailureMessage: "Finance checkpoint succeeded but development completion failed.",
            ProcessedCheckpointCount: 2,
            CompletedResultJson: null,
            UpdatedAt: new DateTimeOffset(2026, 3, 10, 8, 30, 0, TimeSpan.Zero));

        await repository.UpsertAsync(gameId, state);

        var loaded = await repository.GetAsync(gameId, state.WorkflowKey);

        Assert.NotNull(loaded);
        Assert.Equal(TimeProgressionWorkflowStatus.Failed, loaded!.Status);
        Assert.Equal(TimeProgressionWorkflowStage.ProcessingCheckpoints, loaded.Stage);
        Assert.Equal(TimeProgressionWorkflowFailureDisposition.ManualRecoveryRequired, loaded.FailureDisposition);
        Assert.Equal(2, loaded.ProcessedCheckpointCount);
        Assert.Equal(state.FailureMessage, loaded.FailureMessage);
    }

    [Fact]
    public async Task UpsertAsync_OverwritesExistingWorkflowState()
    {
        using var fixture = new TestGameStateDatabase();
        var repository = new SqliteTimeProgressionWorkflowRepository(fixture.Database);
        var gameId = Guid.NewGuid();
        const string workflowKey = "advance:2026-01-01:SeasonStart:2026-03-10:-:-";

        await repository.UpsertAsync(gameId, new TimeProgressionWorkflowState(
            workflowKey,
            "Advance",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 3, 10),
            TimeCheckpointType.SeasonStart.ToString(),
            "Season Start",
            null,
            null,
            TimeProgressionWorkflowStatus.InProgress,
            TimeProgressionWorkflowStage.LoadingPrerequisites,
            TimeProgressionWorkflowFailureDisposition.RetrySafe,
            null,
            0,
            null,
            new DateTimeOffset(2026, 3, 10, 8, 0, 0, TimeSpan.Zero)));

        await repository.UpsertAsync(gameId, new TimeProgressionWorkflowState(
            workflowKey,
            "Advance",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 3, 10),
            TimeCheckpointType.SeasonStart.ToString(),
            "Season Start",
            null,
            null,
            TimeProgressionWorkflowStatus.Completed,
            TimeProgressionWorkflowStage.Completed,
            TimeProgressionWorkflowFailureDisposition.RetrySafe,
            null,
            3,
            "{\"completed\":true}",
            new DateTimeOffset(2026, 3, 10, 9, 15, 0, TimeSpan.Zero)));

        var loaded = await repository.GetAsync(gameId, workflowKey);

        Assert.NotNull(loaded);
        Assert.Equal(TimeProgressionWorkflowStatus.Completed, loaded!.Status);
        Assert.Equal(TimeProgressionWorkflowStage.Completed, loaded.Stage);
        Assert.Equal(3, loaded.ProcessedCheckpointCount);
        Assert.Equal("{\"completed\":true}", loaded.CompletedResultJson);
    }
}
