using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Tests.Support;

namespace GrandPrixTycoon.Tests.Unit.Game.Car;

public sealed class CarPerformanceCalculatorTests
{
    [Fact]
    public void Calculate_ComputesWeightedAttributeAveragesAcrossParts()
    {
        var parts = new[]
        {
            PartSpecTestFactory.Create(
                7,
                PartCategory.FrontWing,
                1,
                "Front Wing",
                new Dictionary<CarAttribute, int>
                {
                    [CarAttribute.TurnInResponse] = 80,
                    [CarAttribute.MediumSpeedCornering] = 70,
                    [CarAttribute.LowSpeedCornering] = 60,
                    [CarAttribute.HighSpeedCornering] = 50
                },
                reliabilityRating: 60),
            PartSpecTestFactory.Create(
                7,
                PartCategory.Steering,
                1,
                "Steering",
                new Dictionary<CarAttribute, int>
                {
                    [CarAttribute.TurnInResponse] = 50,
                    [CarAttribute.SetupWindow] = 65,
                    [CarAttribute.MediumSpeedCornering] = 55
                },
                reliabilityRating: 40)
        };

        var snapshot = CarPerformanceCalculator.Calculate(7, parts);

        Assert.Equal(67, snapshot.Attributes[CarAttribute.TurnInResponse]);
        Assert.Equal(63, snapshot.Attributes[CarAttribute.MediumSpeedCornering]);
        Assert.Equal(60, snapshot.Attributes[CarAttribute.LowSpeedCornering]);
        Assert.Equal(50, snapshot.Attributes[CarAttribute.HighSpeedCornering]);
        Assert.Equal(65, snapshot.Attributes[CarAttribute.SetupWindow]);
        Assert.Equal(61, snapshot.OverallRating);
    }

    [Fact]
    public void Calculate_UsesReliabilityContributionWeightingForReliabilityRating()
    {
        var parts = new[]
        {
            PartSpecTestFactory.Create(
                7,
                PartCategory.Chassis,
                1,
                "Chassis",
                new Dictionary<CarAttribute, int> { [CarAttribute.EntryStability] = 60 },
                reliabilityRating: 40),
            PartSpecTestFactory.Create(
                7,
                PartCategory.PowerUnit,
                1,
                "Power Unit",
                new Dictionary<CarAttribute, int> { [CarAttribute.PowerOutput] = 90 },
                reliabilityRating: 90)
        };

        var snapshot = CarPerformanceCalculator.Calculate(7, parts);

        Assert.Equal(66, snapshot.ReliabilityRating);
    }

    [Fact]
    public void Calculate_ClampsDerivedAttributesIntoAllowedRange()
    {
        var parts = new[]
        {
            PartSpecTestFactory.Create(
                7,
                PartCategory.PowerUnit,
                1,
                "Power Unit",
                new Dictionary<CarAttribute, int>
                {
                    [CarAttribute.PowerOutput] = 200,
                    [CarAttribute.EnergyDeployment] = -30
                },
                reliabilityRating: 120)
        };

        var snapshot = CarPerformanceCalculator.Calculate(7, parts);

        Assert.Equal(99, snapshot.Attributes[CarAttribute.PowerOutput]);
        Assert.Equal(1, snapshot.Attributes[CarAttribute.EnergyDeployment]);
        Assert.Equal(99, snapshot.ReliabilityRating);
    }
}
