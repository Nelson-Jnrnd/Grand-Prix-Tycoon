using GrandPrixTycoon.Application.Game.Rules;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class SeriesSimulationProfileProvider : ISeriesSimulationProfileProvider
{
    private static readonly IReadOnlyDictionary<string, SeriesSimulationProfile> Profiles =
        new Dictionary<string, SeriesSimulationProfile>(StringComparer.OrdinalIgnoreCase)
        {
            [SeriesSlug.F1] = new(
                SeriesSlug.F1,
                IsSpecSeries: false,
                UsesEnergyDeployment: true,
                HardwareDifferentiationFactor: 1.00,
                SetupInfluence: 0.70,
                TireInfluence: 0.80,
                ReliabilityInfluence: 0.90,
                SpecPerformanceCompression: 1.00,
                DeratingRiskScale: 1.00,
                FailureRiskScale: 1.00),
            [SeriesSlug.F2] = new(
                SeriesSlug.F2,
                IsSpecSeries: true,
                UsesEnergyDeployment: false,
                HardwareDifferentiationFactor: 0.72,
                SetupInfluence: 0.85,
                TireInfluence: 0.85,
                ReliabilityInfluence: 0.75,
                SpecPerformanceCompression: 0.86,
                DeratingRiskScale: 0.80,
                FailureRiskScale: 0.80),
            [SeriesSlug.F3] = new(
                SeriesSlug.F3,
                IsSpecSeries: true,
                UsesEnergyDeployment: false,
                HardwareDifferentiationFactor: 0.68,
                SetupInfluence: 0.82,
                TireInfluence: 0.80,
                ReliabilityInfluence: 0.72,
                SpecPerformanceCompression: 0.84,
                DeratingRiskScale: 0.78,
                FailureRiskScale: 0.78),
            [SeriesSlug.FormulaE] = new(
                SeriesSlug.FormulaE,
                IsSpecSeries: false,
                UsesEnergyDeployment: true,
                HardwareDifferentiationFactor: 0.82,
                SetupInfluence: 0.78,
                TireInfluence: 0.65,
                ReliabilityInfluence: 0.82,
                SpecPerformanceCompression: 0.94,
                DeratingRiskScale: 0.90,
                FailureRiskScale: 0.88),
            [SeriesSlug.IndyCar] = new(
                SeriesSlug.IndyCar,
                IsSpecSeries: true,
                UsesEnergyDeployment: true,
                HardwareDifferentiationFactor: 0.76,
                SetupInfluence: 0.90,
                TireInfluence: 0.88,
                ReliabilityInfluence: 0.78,
                SpecPerformanceCompression: 0.88,
                DeratingRiskScale: 0.82,
                FailureRiskScale: 0.84)
        };

    private static readonly SeriesSimulationProfile Default = new(
        "default",
        IsSpecSeries: false,
        UsesEnergyDeployment: false,
        HardwareDifferentiationFactor: 0.90,
        SetupInfluence: 0.75,
        TireInfluence: 0.75,
        ReliabilityInfluence: 0.80,
        SpecPerformanceCompression: 1.00,
        DeratingRiskScale: 1.00,
        FailureRiskScale: 1.00);

    public SeriesSimulationProfileProvider(ISeriesSimulationProfileValidator validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        validator.ValidateOrThrow(Profiles.Values, Default);
    }

    public SeriesSimulationProfile GetProfile(string? seriesSlug) =>
        seriesSlug is not null && Profiles.TryGetValue(seriesSlug, out var profile)
            ? profile
            : Default;
}
