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
            // Turn-in initiates corner entry; front wing provides apex and high-speed load
            [CarAttribute.TurnInResponse]      = 0.40,
            [CarAttribute.MediumSpeedCornering]= 0.25,
            [CarAttribute.LowSpeedCornering]   = 0.20,
            [CarAttribute.HighSpeedCornering]  = 0.15,
        },
        [PartCategory.RearWing] = new Dictionary<CarAttribute, double>
        {
            // Rear wing: high-speed stability and cornering primary; drag efficiency is the tradeoff
            [CarAttribute.HighSpeedStability]  = 0.30,
            [CarAttribute.HighSpeedCornering]  = 0.25,
            [CarAttribute.DragEfficiency]      = 0.25,
            [CarAttribute.MediumSpeedCornering]= 0.20,
        },
        [PartCategory.Floor] = new Dictionary<CarAttribute, double>
        {
            // Floor / underbody: downforce platform for high-speed cornering and ground-effect stability
            [CarAttribute.MediumSpeedCornering] = 0.30,
            [CarAttribute.HighSpeedCornering]   = 0.30,
            [CarAttribute.HighSpeedStability]   = 0.25,
            [CarAttribute.TireManagement]       = 0.15,
        },
        [PartCategory.Sidepods] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.DragEfficiency]      = 0.30,
            [CarAttribute.HighSpeedStability]  = 0.20,
            [CarAttribute.Reliability]         = 0.20,
        },
        [PartCategory.Suspension] = new Dictionary<CarAttribute, double>
        {
            // Suspension: geometry defines setup window; rear suspension drives traction on corner exit
            [CarAttribute.SetupWindow]       = 0.25,
            [CarAttribute.TireManagement]    = 0.25,
            [CarAttribute.Traction]          = 0.20,
            [CarAttribute.LowSpeedCornering] = 0.15,
            [CarAttribute.EntryStability]    = 0.15,
        },
        [PartCategory.PowerUnit] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.PowerOutput]       = 0.50,
            [CarAttribute.Reliability]       = 0.20,
            [CarAttribute.EnergyDeployment]  = 0.20,
        },
        [PartCategory.Gearbox] = new Dictionary<CarAttribute, double>
        {
            // Differential controls corner-exit traction; gearbox durability and setup flexibility
            [CarAttribute.Traction]    = 0.40,
            [CarAttribute.Reliability] = 0.35,
            [CarAttribute.SetupWindow] = 0.25,
        },
        [PartCategory.Cooling] = new Dictionary<CarAttribute, double>
        {
            [CarAttribute.Reliability]     = 0.40,
            [CarAttribute.DragEfficiency]  = 0.20,
            [CarAttribute.PowerOutput]     = 0.10,
        },
        [PartCategory.Brakes] = new Dictionary<CarAttribute, double>
        {
            // Braking is primarily about corner entry; brake balance affects tyre loads and hairpin entries
            [CarAttribute.EntryStability]    = 0.50,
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
