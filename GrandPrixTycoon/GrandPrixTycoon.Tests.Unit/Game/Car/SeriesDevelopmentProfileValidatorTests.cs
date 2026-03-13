using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Tests.Unit.Game.Car;

public sealed class SeriesDevelopmentProfileValidatorTests
{
    [Fact]
    public void ValidateOrThrow_AcceptsConfiguredProfiles()
    {
        var validator = new SeriesDevelopmentProfileValidator();

        var ex = Record.Exception(() => validator.ValidateOrThrow(
            SeriesDevelopmentProfiles.GetAllProfiles(),
            SeriesDevelopmentProfiles.GetDefaultProfile()));

        Assert.Null(ex);
    }

    [Fact]
    public void ValidateOrThrow_RejectsProfilesWithoutCapacity()
    {
        var validator = new SeriesDevelopmentProfileValidator();
        var invalid = new SeriesDevelopmentProfile(
            "broken",
            IsSpecSeries: false,
            MaxParallelProjects: 1,
            ProjectCostMultiplier: 1.0m,
            BaseProjectDurationDays: 30,
            DevelopableCategories: new HashSet<PartCategory> { PartCategory.FrontWing },
            AllowedAreas: new HashSet<DevelopmentArea> { DevelopmentArea.Aerodynamics },
            BaseCapacity: 0);

        var ex = Assert.Throws<InvalidOperationException>(() => validator.ValidateOrThrow([invalid], invalid));

        Assert.Contains("positive base capacity", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
