using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Infrastructure.Finance;
using GrandPrixTycoon.Tests.Support;

namespace GrandPrixTycoon.Tests.Integration.Infrastructure.Finance;

public sealed class SqliteFinanceRepositoryTests
{
    [Fact]
    public async Task Repository_RoundTripsStateTransactionsAndObligations()
    {
        using var fixture = new TestGameStateDatabase();
        var repository = new SqliteFinanceRepository(fixture.Database);
        var gameId = Guid.NewGuid();
        const int teamId = 17;

        var state = new TeamFinanceState(teamId, 1_500_000m, 10_000_000m, 202603);
        var transaction = new FinancialTransaction(
            Guid.NewGuid(),
            teamId,
            new DateOnly(2026, 3, 15),
            -250_000m,
            TransactionCategory.DevelopmentSpending,
            "Floor update",
            "dev:floor:v2");
        var obligation = new RecurringObligation(
            Guid.NewGuid(),
            teamId,
            "Driver Salary",
            -100_000m,
            TransactionCategory.DriverSalary,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            "contract:driver-1",
            true);

        await repository.UpsertStateAsync(gameId, state);
        await repository.AddTransactionAsync(gameId, transaction);
        await repository.AddObligationAsync(gameId, obligation);

        var loadedState = await repository.GetStateAsync(gameId, teamId);
        var transactions = await repository.GetTransactionsAsync(gameId, teamId);
        var exists = await repository.ExistsTransactionAsync(gameId, teamId, TransactionCategory.DevelopmentSpending, "dev:floor:v2");
        var loadedObligation = await repository.GetObligationByReferenceAsync(gameId, teamId, "contract:driver-1");

        Assert.NotNull(loadedState);
        Assert.Equal(state.Treasury, loadedState!.Treasury);
        Assert.Single(transactions);
        Assert.Equal(transaction.Description, transactions[0].Description);
        Assert.True(exists);
        Assert.NotNull(loadedObligation);
        Assert.Equal(obligation.MonthlyAmount, loadedObligation!.MonthlyAmount);
    }

    [Fact]
    public async Task Repository_UpdatesExistingObligationById()
    {
        using var fixture = new TestGameStateDatabase();
        var repository = new SqliteFinanceRepository(fixture.Database);
        var gameId = Guid.NewGuid();

        var obligation = new RecurringObligation(
            Guid.NewGuid(),
            12,
            "Chief Designer Salary",
            -80_000m,
            TransactionCategory.StaffSalary,
            new DateOnly(2026, 1, 1),
            null,
            "staff:chief-designer",
            true);

        await repository.AddObligationAsync(gameId, obligation);

        var updated = new RecurringObligation(
            obligation.Id,
            obligation.TeamId,
            "Chief Designer Salary",
            -95_000m,
            TransactionCategory.StaffSalary,
            obligation.StartDate,
            new DateOnly(2027, 1, 1),
            obligation.ReferenceId,
            false);

        await repository.UpdateObligationAsync(gameId, updated);

        var loaded = await repository.GetObligationByReferenceAsync(gameId, obligation.TeamId, obligation.ReferenceId!);
        Assert.NotNull(loaded);
        Assert.Equal(-95_000m, loaded!.MonthlyAmount);
        Assert.Equal(new DateOnly(2027, 1, 1), loaded.EndDate);
        Assert.False(loaded.IsActive);
    }
}
