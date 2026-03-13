using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Tests.Support;

public static class PartSpecTestFactory
{
    public static PartSpec Create(
        int teamId,
        PartCategory category,
        int version,
        string name,
        IReadOnlyDictionary<CarAttribute, int>? contributions = null,
        int reliabilityRating = 50)
    {
        return new PartSpec(
            Guid.NewGuid(),
            teamId,
            category,
            version,
            name,
            contributions ?? new Dictionary<CarAttribute, int>(),
            reliabilityRating,
            new DateOnly(2026, 1, 1));
    }
}
