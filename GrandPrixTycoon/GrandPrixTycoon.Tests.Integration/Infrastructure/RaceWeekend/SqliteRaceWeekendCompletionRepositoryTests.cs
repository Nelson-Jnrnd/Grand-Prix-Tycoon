using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Infrastructure.RaceWeekend;
using GrandPrixTycoon.Tests.Support;

namespace GrandPrixTycoon.Tests.Integration.Infrastructure.RaceWeekend;

public sealed class SqliteRaceWeekendCompletionRepositoryTests
{
    [Fact]
    public async Task UpsertAsync_PersistsAndReturnsCompletionState()
    {
        using var fixture = new TestGameStateDatabase();
        var repository = new SqliteRaceWeekendCompletionRepository(fixture.Database);
        var gameId = Guid.NewGuid();

        var state = new RaceWeekendCompletionState(
            Round: 5,
            RaceId: 205,
            RaceName: "Monaco Grand Prix",
            Stage: RaceWeekendCompletionStage.FinanceApplied,
            FailureStage: RaceWeekendFailureStage.None,
            FailureMessage: null,
            OfficialWeekendJson: "{\"official\":true}",
            ChampionshipApplyJson: "{\"championship\":true}",
            FinanceEffectJson: "{\"finance\":true}",
            PostRaceAdvanceJson: null,
            UpdatedAt: new DateTimeOffset(2026, 5, 25, 15, 30, 0, TimeSpan.Zero));

        await repository.UpsertAsync(gameId, state);

        var loaded = await repository.GetAsync(gameId, 5);

        Assert.NotNull(loaded);
        Assert.Equal(RaceWeekendCompletionStage.FinanceApplied, loaded!.Stage);
        Assert.Equal("{\"official\":true}", loaded.OfficialWeekendJson);
        Assert.Equal("{\"championship\":true}", loaded.ChampionshipApplyJson);
        Assert.Equal("{\"finance\":true}", loaded.FinanceEffectJson);
    }

    [Fact]
    public async Task UpsertAsync_OverwritesExistingRoundState()
    {
        using var fixture = new TestGameStateDatabase();
        var repository = new SqliteRaceWeekendCompletionRepository(fixture.Database);
        var gameId = Guid.NewGuid();

        await repository.UpsertAsync(gameId, new RaceWeekendCompletionState(
            Round: 8,
            RaceId: 808,
            RaceName: "British Grand Prix",
            Stage: RaceWeekendCompletionStage.Officialized,
            FailureStage: RaceWeekendFailureStage.None,
            FailureMessage: null,
            OfficialWeekendJson: "{\"version\":1}",
            ChampionshipApplyJson: null,
            FinanceEffectJson: null,
            PostRaceAdvanceJson: null,
            UpdatedAt: new DateTimeOffset(2026, 7, 10, 9, 0, 0, TimeSpan.Zero)));

        await repository.UpsertAsync(gameId, new RaceWeekendCompletionState(
            Round: 8,
            RaceId: 808,
            RaceName: "British Grand Prix",
            Stage: RaceWeekendCompletionStage.Completed,
            FailureStage: RaceWeekendFailureStage.Progression,
            FailureMessage: "Progression resumed after retry.",
            OfficialWeekendJson: "{\"version\":2}",
            ChampionshipApplyJson: "{\"applied\":true}",
            FinanceEffectJson: "{\"cost\":-150000}",
            PostRaceAdvanceJson: "{\"advanced\":true}",
            UpdatedAt: new DateTimeOffset(2026, 7, 10, 11, 45, 0, TimeSpan.Zero)));

        var loaded = await repository.GetAsync(gameId, 8);

        Assert.NotNull(loaded);
        Assert.Equal(RaceWeekendCompletionStage.Completed, loaded!.Stage);
        Assert.Equal(RaceWeekendFailureStage.Progression, loaded.FailureStage);
        Assert.Equal("Progression resumed after retry.", loaded.FailureMessage);
        Assert.Equal("{\"version\":2}", loaded.OfficialWeekendJson);
        Assert.Equal("{\"advanced\":true}", loaded.PostRaceAdvanceJson);
    }
}
