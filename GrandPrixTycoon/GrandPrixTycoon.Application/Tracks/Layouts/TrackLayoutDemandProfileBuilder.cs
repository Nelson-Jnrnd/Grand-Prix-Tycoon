using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackLayoutDemandProfileBuilder : ITrackLayoutDemandProfileBuilder
{
    public TrackDemandProfile Build(TrackLayoutDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var lapLength = Math.Max(document.LapLengthMeters, 1d);
        var minisectors = document.Minisectors
            .OrderBy(x => x.Sequence)
            .Select(x =>
            {
                var length = Math.Max(0d, x.EndDistanceMeters - x.StartDistanceMeters);
                var weight = length / lapLength;
                return new MinisectorDefinition(
                    x.Phase,
                    x.SpeedClass,
                    weight,
                    x.TireStress,
                    x.ReliabilityStress,
                    x.EnergyRelevance);
            })
            .ToList();

        var totalWeight = minisectors.Sum(x => x.Weight);
        var normalized = minisectors
            .Select(x => x with { Weight = totalWeight > 0d ? x.Weight / totalWeight : 0d })
            .ToList();

        var summaries = new List<TrackDemandSummary>
        {
            new("Low-Speed", normalized.Where(x => x.SpeedClass == MinisectorSpeedClass.Low).Sum(x => x.Weight)),
            new("Medium-Speed", normalized.Where(x => x.SpeedClass == MinisectorSpeedClass.Medium).Sum(x => x.Weight)),
            new("High-Speed", normalized.Where(x => x.SpeedClass == MinisectorSpeedClass.High).Sum(x => x.Weight)),
            new("Straight-Line", normalized.Where(x => x.Phase == MinisectorPhase.Straight).Sum(x => x.Weight)),
            new("Tire Stress", normalized.Sum(x => x.Weight * x.TireStress)),
            new("Reliability Stress", normalized.Sum(x => x.Weight * x.ReliabilityStress))
        };

        var profileName = string.IsNullOrWhiteSpace(document.VariantName)
            ? document.TrackName
            : $"{document.TrackName} ({document.VariantName})";

        return new TrackDemandProfile(profileName, normalized, summaries);
    }
}
