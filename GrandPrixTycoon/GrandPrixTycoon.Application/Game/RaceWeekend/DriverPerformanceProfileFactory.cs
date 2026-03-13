using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class DriverPerformanceProfileFactory : IDriverPerformanceProfileFactory
{
    public DriverBridgeInput Create(Guid gameId, int raceId, EntryDriverInfo driver, int? teamId)
    {
        ArgumentNullException.ThrowIfNull(driver);

        // Deterministic placeholder until a formal driver model exists.
        var key = $"{gameId:N}:{raceId}:{teamId}:{driver.PageId}:{driver.DriverName}";

        return new DriverBridgeInput(
            EntryExecution: StableRandom.Range(42, 84, key, "entry"),
            ApexExecution: StableRandom.Range(42, 84, key, "apex"),
            ExitExecution: StableRandom.Range(42, 84, key, "exit"),
            StraightExecution: StableRandom.Range(42, 84, key, "straight"),
            Consistency: StableRandom.Range(40, 86, key, "consistency"),
            TirePreservation: StableRandom.Range(38, 82, key, "tire"));
    }
}
