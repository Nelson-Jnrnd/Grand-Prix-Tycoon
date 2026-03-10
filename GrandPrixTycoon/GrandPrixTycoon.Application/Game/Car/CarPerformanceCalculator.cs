using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Application.Game.Car;

/// <summary>
/// Computes a CarSnapshot from a team's installed parts.
/// Each attribute value is the weighted average of part contributions
/// for that attribute, normalised across all contributing parts.
/// </summary>
public static class CarPerformanceCalculator
{
    public static CarSnapshot Calculate(int teamId, IReadOnlyList<PartSpec> parts)
    {
        var attributes = new Dictionary<CarAttribute, int>();

        foreach (var attr in Enum.GetValues<CarAttribute>())
        {
            double weightedSum = 0;
            double totalWeight = 0;

            foreach (var part in parts)
            {
                var weights = PartAttributeMapping.GetWeights(part.Category);
                if (!weights.TryGetValue(attr, out var weight))
                    continue;

                var contribution = part.AttributeContributions.TryGetValue(attr, out var v) ? v : 0;
                weightedSum += contribution * weight;
                totalWeight += weight;
            }

            if (totalWeight > 0)
                attributes[attr] = Math.Clamp((int)Math.Round(weightedSum / totalWeight), 1, 99);
        }

        var overallRating = attributes.Count > 0
            ? (int)Math.Round(attributes.Values.Average())
            : 0;

        // Reliability: weighted by how much each part contributes to the Reliability attribute
        double relSum = 0;
        double relWeight = 0;
        foreach (var part in parts)
        {
            var weights = PartAttributeMapping.GetWeights(part.Category);
            var relContrib = weights.GetValueOrDefault(CarAttribute.Reliability, 0.0);
            var w = 1.0 + relContrib;
            relSum += part.ReliabilityRating * w;
            relWeight += w;
        }

        var reliabilityRating = relWeight > 0
            ? Math.Clamp((int)Math.Round(relSum / relWeight), 1, 99)
            : 0;

        return new CarSnapshot(teamId, attributes, overallRating, reliabilityRating, parts);
    }
}
