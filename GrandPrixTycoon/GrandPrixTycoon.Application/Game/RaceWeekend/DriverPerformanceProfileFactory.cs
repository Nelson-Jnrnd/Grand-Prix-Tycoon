using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class DriverPerformanceProfileFactory : IDriverPerformanceProfileFactory
{
    public DriverPerformanceProfile Create(Guid gameId, int raceId, EntryDriverInfo driver, int? teamId)
    {
        ArgumentNullException.ThrowIfNull(driver);

        // Deterministic generated baseline until a formal driver model exists.
        var key = $"{gameId:N}:{raceId}:{teamId}:{driver.PageId}:{driver.DriverName}";

        return new DriverPerformanceProfile(
            BrakingCommitment: StableRandom.Range(42, 84, key, "braking"),
            CornerPrecision: StableRandom.Range(42, 84, key, "corner"),
            TractionApplication: StableRandom.Range(42, 84, key, "traction"),
            Consistency: StableRandom.Range(40, 86, key, "consistency"),
            TirePreservation: StableRandom.Range(38, 82, key, "tire"));
    }
}
