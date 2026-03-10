using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Application.Game.Car;

/// <summary>
/// Defines which CarAttributes each PartCategory contributes to,
/// and with what relative weight (0.0–1.0).
/// Used by CarPerformanceCalculator to derive a CarSnapshot from parts.
/// </summary>
public static class PartAttributeMapping
{
    public static IReadOnlyDictionary<CarAttribute, double> GetWeights(PartCategory category) =>
        Weights.TryGetValue(category, out var w) ? w : Empty;

    public static IEnumerable<PartCategory> GetContributingCategories(CarAttribute attribute) =>
        Weights
            .Where(kv => kv.Value.ContainsKey(attribute))
            .Select(kv => kv.Key);

    private static readonly IReadOnlyDictionary<CarAttribute, double> Empty =
        new Dictionary<CarAttribute, double>();

    private static readonly Dictionary<PartCategory, IReadOnlyDictionary<CarAttribute, double>> Weights = new()
    {
        [PartCategory.Chassis] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.EntryStability]     = 0.30,
            [CarAttribute.HighSpeedStability] = 0.20,
            [CarAttribute.SetupWindow]        = 0.20,
            [CarAttribute.Reliability]        = 0.10,
        },
        [PartCategory.FrontWing] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.TurnInResponse]      = 0.40,
            [CarAttribute.LowSpeedCornering]   = 0.30,
            [CarAttribute.MediumSpeedCornering]= 0.20,
            [CarAttribute.DragEfficiency]      = 0.10,
        },
        [PartCategory.RearWing] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.HighSpeedStability]  = 0.30,
            [CarAttribute.Traction]            = 0.20,
            [CarAttribute.DragEfficiency]      = 0.30,
            [CarAttribute.HighSpeedCornering]  = 0.10,
        },
        [PartCategory.Floor] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.MediumSpeedCornering] = 0.30,
            [CarAttribute.HighSpeedCornering]   = 0.30,
            [CarAttribute.EntryStability]       = 0.20,
            [CarAttribute.TireManagement]       = 0.10,
        },
        [PartCategory.Sidepods] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.DragEfficiency]      = 0.30,
            [CarAttribute.HighSpeedStability]  = 0.20,
            [CarAttribute.Reliability]         = 0.20,
        },
        [PartCategory.Suspension] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.SetupWindow]       = 0.30,
            [CarAttribute.TireManagement]    = 0.30,
            [CarAttribute.LowSpeedCornering] = 0.20,
            [CarAttribute.EntryStability]    = 0.10,
        },
        [PartCategory.PowerUnit] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.PowerOutput]       = 0.50,
            [CarAttribute.Reliability]       = 0.20,
            [CarAttribute.EnergyDeployment]  = 0.20,
        },
        [PartCategory.Gearbox] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.Traction]    = 0.30,
            [CarAttribute.Reliability] = 0.30,
            [CarAttribute.PowerOutput] = 0.10,
        },
        [PartCategory.Cooling] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.Reliability]     = 0.40,
            [CarAttribute.DragEfficiency]  = 0.20,
            [CarAttribute.PowerOutput]     = 0.10,
        },
        [PartCategory.Brakes] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.EntryStability]    = 0.30,
            [CarAttribute.LowSpeedCornering] = 0.20,
            [CarAttribute.TireManagement]    = 0.20,
            [CarAttribute.Reliability]       = 0.10,
        },
        [PartCategory.Steering] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.TurnInResponse]      = 0.30,
            [CarAttribute.SetupWindow]         = 0.20,
            [CarAttribute.MediumSpeedCornering]= 0.20,
        },
    };
}
