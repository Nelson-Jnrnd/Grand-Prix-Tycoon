using GrandPrixTycoon.Application.Game.RaceWeekend;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend;

public sealed class SeriesSimulationProfileValidatorTests
{
    [Fact]
    public void ProviderCtor_AcceptsConfiguredProfiles()
    {
        var ex = Record.Exception(() => new SeriesSimulationProfileProvider(new SeriesSimulationProfileValidator()));

        Assert.Null(ex);
    }

    [Fact]
    public void ValidateOrThrow_RejectsOutOfRangeCompression()
    {
        var validator = new SeriesSimulationProfileValidator();
        var invalid = new SeriesSimulationProfile(
            "broken",
            IsSpecSeries: true,
            UsesEnergyDeployment: false,
            HardwareDifferentiationFactor: 0.8,
            SetupInfluence: 0.8,
            TireInfluence: 0.8,
            ReliabilityInfluence: 0.8,
            SpecPerformanceCompression: 1.2,
            DeratingRiskScale: 1.0,
            FailureRiskScale: 1.0);

        var ex = Assert.Throws<InvalidOperationException>(() => validator.ValidateOrThrow([invalid], invalid));

        Assert.Contains("SpecPerformanceCompression", ex.Message, StringComparison.Ordinal);
    }
}
