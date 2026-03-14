using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.Tests.Unit.Tracks.Layouts;

public sealed class TrackLayoutSerializerTests
{
    private readonly TrackLayoutSerializer _serializer = new();

    [Fact]
    public void SerializeAndDeserialize_RoundTripsValidDocument()
    {
        var document = TrackLayoutTestData.CreateValidDocument();

        var json = _serializer.Serialize(document);
        var roundTripped = _serializer.Deserialize(json);

        Assert.Equal(document.LayoutId, roundTripped.LayoutId);
        Assert.Equal(document.TrackId, roundTripped.TrackId);
        Assert.Equal(document.VariantSlug, roundTripped.VariantSlug);
        Assert.Equal(document.Geometry.Points, roundTripped.Geometry.Points);
        Assert.Equal(document.Minisectors, roundTripped.Minisectors);
    }

    [Fact]
    public void Serialize_UsesDeterministicOrderingAndTrailingNewline()
    {
        var document = TrackLayoutTestData.CreateValidDocument();

        var json = _serializer.Serialize(document);

        Assert.EndsWith("\n", json, StringComparison.Ordinal);
        Assert.True(json.IndexOf("\"SchemaVersion\"", StringComparison.Ordinal) <
                    json.IndexOf("\"LayoutId\"", StringComparison.Ordinal));
        Assert.True(json.IndexOf("\"LayoutId\"", StringComparison.Ordinal) <
                    json.IndexOf("\"TrackId\"", StringComparison.Ordinal));
        Assert.True(json.IndexOf("\"Geometry\"", StringComparison.Ordinal) <
                    json.IndexOf("\"Minisectors\"", StringComparison.Ordinal));
    }

    [Fact]
    public void Deserialize_RejectsUnknownEnumValue()
    {
        var json = """
        {
          "SchemaVersion": 1,
          "LayoutId": "7-main-layout",
          "TrackId": 7,
          "VariantSlug": "main-layout",
          "TrackName": "Test Circuit",
          "VariantName": "Main Layout",
          "LapLengthMeters": 5000,
          "StartFinishDistanceMeters": 100,
          "Geometry": {
            "CoordinateSpace": "Normalized2D",
            "IsClosedLoop": true,
            "Points": [
              { "Sequence": 1, "X": 0.1, "Y": 0.1, "DistanceMeters": 0 },
              { "Sequence": 2, "X": 0.9, "Y": 0.1, "DistanceMeters": 2500 },
              { "Sequence": 3, "X": 0.1, "Y": 0.1, "DistanceMeters": 5000 }
            ]
          },
          "Minisectors": [
            {
              "Sequence": 1,
              "Label": "S1",
              "StartDistanceMeters": 0,
              "EndDistanceMeters": 5000,
              "Phase": "UnknownPhase",
              "SpeedClass": "Medium",
              "TireStress": 0.5,
              "ReliabilityStress": 0.5,
              "EnergyRelevance": 0.5
            }
          ]
        }
        """;

        var ex = Assert.Throws<InvalidOperationException>(() => _serializer.Deserialize(json));

        Assert.Contains("Invalid track layout JSON", ex.Message, StringComparison.Ordinal);
    }
}

internal static class TrackLayoutTestData
{
    public static TrackLayoutDocument CreateValidDocument() =>
        new()
        {
            SchemaVersion = 1,
            LayoutId = "7-main-layout",
            TrackId = 7,
            VariantSlug = "main-layout",
            TrackName = "Test Circuit",
            VariantName = "Main Layout",
            LapLengthMeters = 5000,
            StartFinishDistanceMeters = 100,
            Country = "UK",
            Locality = "Towcester",
            Geometry = new TrackLayoutGeometry
            {
                CoordinateSpace = TrackLayoutSchema.CoordinateSpaceNormalized2D,
                IsClosedLoop = true,
                Points =
                [
                    new TrackLayoutPoint { Sequence = 1, X = 0.1, Y = 0.1, DistanceMeters = 0 },
                    new TrackLayoutPoint { Sequence = 2, X = 0.9, Y = 0.1, DistanceMeters = 1666.67 },
                    new TrackLayoutPoint { Sequence = 3, X = 0.9, Y = 0.9, DistanceMeters = 3333.33 },
                    new TrackLayoutPoint { Sequence = 4, X = 0.1, Y = 0.1, DistanceMeters = 5000 }
                ]
            },
            Minisectors =
            [
                new TrackLayoutMinisector
                {
                    Sequence = 1,
                    Label = "Start Straight",
                    StartDistanceMeters = 0,
                    EndDistanceMeters = 1500,
                    Phase = MinisectorPhase.Straight,
                    SpeedClass = MinisectorSpeedClass.High,
                    TireStress = 0.2,
                    ReliabilityStress = 0.3,
                    EnergyRelevance = 0.8
                },
                new TrackLayoutMinisector
                {
                    Sequence = 2,
                    Label = "Mid Complex",
                    StartDistanceMeters = 1500,
                    EndDistanceMeters = 3500,
                    Phase = MinisectorPhase.Apex,
                    SpeedClass = MinisectorSpeedClass.Medium,
                    TireStress = 0.7,
                    ReliabilityStress = 0.5,
                    EnergyRelevance = 0.4
                },
                new TrackLayoutMinisector
                {
                    Sequence = 3,
                    Label = "Final Exit",
                    StartDistanceMeters = 3500,
                    EndDistanceMeters = 5000,
                    Phase = MinisectorPhase.Exit,
                    SpeedClass = MinisectorSpeedClass.Low,
                    TireStress = 0.6,
                    ReliabilityStress = 0.4,
                    EnergyRelevance = 0.3
                }
            ]
        };
}
