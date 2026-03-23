using GrandPrixTycoon.Domain.Simulation.Drivers;
using System.Text.RegularExpressions;

namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackLayoutValidator : ITrackLayoutValidator
{
    private static readonly Regex VariantSlugRegex = new("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);

    private readonly ITrackCatalog _trackCatalog;

    public TrackLayoutValidator(ITrackCatalog trackCatalog)
    {
        _trackCatalog = trackCatalog ?? throw new ArgumentNullException(nameof(trackCatalog));
    }

    public async Task<TrackLayoutValidationResult> ValidateAsync(TrackLayoutDocument document, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var issues = new List<TrackLayoutIssue>();

        if (document.TrackId <= 0)
        {
            issues.Add(Error("TrackId.Required", "TrackId is required.", nameof(document.TrackId)));
        }
        else
        {
            var track = await _trackCatalog.FindByIdAsync(document.TrackId, ct).ConfigureAwait(false);
            if (track is null)
                issues.Add(Error("TrackId.Unknown", "TrackId must exist in the historical track catalog.", nameof(document.TrackId)));
        }

        if (string.IsNullOrWhiteSpace(document.VariantSlug))
        {
            issues.Add(Error("VariantSlug.Required", "VariantSlug is required.", nameof(document.VariantSlug)));
        }
        else if (!VariantSlugRegex.IsMatch(document.VariantSlug))
        {
            issues.Add(Error("VariantSlug.Format", "VariantSlug must be lowercase kebab-case.", nameof(document.VariantSlug)));
        }

        var expectedLayoutId = TrackLayoutWorkspaceService.BuildLayoutId(document.TrackId, document.VariantSlug);
        if (!string.Equals(document.LayoutId, expectedLayoutId, StringComparison.Ordinal))
        {
            issues.Add(Error("LayoutId.Mismatch", $"LayoutId must equal '{expectedLayoutId}'.", nameof(document.LayoutId)));
        }

        if (!string.Equals(document.Geometry.CoordinateSpace, TrackLayoutSchema.CoordinateSpaceNormalized2D, StringComparison.Ordinal))
        {
            issues.Add(Error("Geometry.CoordinateSpace", "Geometry coordinate space must be Normalized2D.", "Geometry.CoordinateSpace"));
        }

        var orderedPoints = document.Geometry.Points.OrderBy(x => x.Sequence).ToList();
        if (orderedPoints.Count < 2)
        {
            issues.Add(Error("Geometry.Points.Count", "At least two geometry points are required.", "Geometry.Points"));
        }
        else
        {
            ValidatePoints(document, orderedPoints, issues);
        }

        var orderedMinisectors = document.Minisectors.OrderBy(x => x.Sequence).ToList();
        if (orderedMinisectors.Count == 0)
        {
            issues.Add(Error("Minisectors.Required", "At least one minisector is required.", nameof(document.Minisectors)));
        }
        else
        {
            ValidateMinisectors(document, orderedMinisectors, issues);
        }

        ValidateMarkers(document, issues);
        return new TrackLayoutValidationResult(issues);
    }

    private static void ValidatePoints(
        TrackLayoutDocument document,
        IReadOnlyList<TrackLayoutPoint> points,
        ICollection<TrackLayoutIssue> issues)
    {
        if (Math.Abs(points[0].DistanceMeters) > 0.001d)
            issues.Add(Error("Geometry.Points.StartDistance", "The first geometry point distance must be 0.", "Geometry.Points[0].DistanceMeters"));

        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            if (point.X < 0d || point.X > 1d || point.Y < 0d || point.Y > 1d)
                issues.Add(Error("Geometry.Points.Bounds", "Geometry coordinates must stay within [0,1].", $"Geometry.Points[{i}]"));

            if (i > 0 && point.DistanceMeters <= points[i - 1].DistanceMeters)
                issues.Add(Error("Geometry.Points.DistanceOrder", "Geometry distances must strictly increase.", $"Geometry.Points[{i}].DistanceMeters"));
        }

        if (Math.Abs(points[^1].DistanceMeters - document.LapLengthMeters) > 1.0d)
        {
            issues.Add(Error(
                "Geometry.Points.LapLengthMismatch",
                "Final geometry point distance must match LapLengthMeters within 1 meter.",
                $"Geometry.Points[{points.Count - 1}].DistanceMeters"));
        }

        if (TrackLayoutGeometrySelfIntersectionDetector.HasSelfCrossing(points, document.Geometry.IsClosedLoop))
        {
            issues.Add(Warning(
                "Geometry.SelfCrossing",
                "Geometry appears to self-cross. Review the authored loop before canonical save.",
                "Geometry.Points"));
        }
    }

    private static void ValidateMinisectors(
        TrackLayoutDocument document,
        IReadOnlyList<TrackLayoutMinisector> minisectors,
        ICollection<TrackLayoutIssue> issues)
    {
        var lapLength = document.LapLengthMeters;
        var previousEnd = 0d;

        for (var i = 0; i < minisectors.Count; i++)
        {
            var minisector = minisectors[i];
            if (minisector.StartDistanceMeters < 0d || minisector.EndDistanceMeters > lapLength)
                issues.Add(Error("Minisectors.Bounds", "Minisector ranges must stay within [0, LapLengthMeters].", $"Minisectors[{i}]"));

            if (minisector.EndDistanceMeters <= minisector.StartDistanceMeters)
                issues.Add(Error("Minisectors.Length", "Minisector end distance must be greater than start distance.", $"Minisectors[{i}]"));

            if (i == 0 && Math.Abs(minisector.StartDistanceMeters) > 0.001d)
                issues.Add(Error("Minisectors.Start", "Minisectors must start at 0.", $"Minisectors[{i}].StartDistanceMeters"));

            if (Math.Abs(minisector.StartDistanceMeters - previousEnd) > 0.001d)
                issues.Add(Error("Minisectors.Coverage", "Minisectors must be contiguous and non-overlapping.", $"Minisectors[{i}]"));

            previousEnd = minisector.EndDistanceMeters;

            ValidateBoundedValue(minisector.TireStress, "TireStress", i, issues);
            ValidateBoundedValue(minisector.ReliabilityStress, "ReliabilityStress", i, issues);
            ValidateBoundedValue(minisector.EnergyRelevance, "EnergyRelevance", i, issues);

            if (!Enum.IsDefined(minisector.Phase))
                issues.Add(Error("Minisectors.Phase", "Minisector phase must be a known enum value.", $"Minisectors[{i}].Phase"));

            if (!Enum.IsDefined(minisector.SpeedClass))
                issues.Add(Error("Minisectors.SpeedClass", "Minisector speed class must be a known enum value.", $"Minisectors[{i}].SpeedClass"));

            var length = minisector.EndDistanceMeters - minisector.StartDistanceMeters;
            if (length < Math.Max(lapLength * 0.01d, 15d))
                issues.Add(Warning("Minisectors.Tiny", "Minisector is suspiciously small.", $"Minisectors[{i}]"));

            if (length > Math.Max(lapLength * 0.25d, 250d) && string.IsNullOrWhiteSpace(minisector.Label))
                issues.Add(Warning("Minisectors.UnlabeledLongRange", "Long minisector ranges should be labeled.", $"Minisectors[{i}]"));

            if (i > 0)
            {
                var previous = minisectors[i - 1];
                if (string.Equals(previous.Label, minisector.Label, StringComparison.OrdinalIgnoreCase) &&
                    previous.Phase == minisector.Phase &&
                    previous.SpeedClass == minisector.SpeedClass &&
                    Math.Abs(previous.TireStress - minisector.TireStress) < 0.0001d &&
                    Math.Abs(previous.ReliabilityStress - minisector.ReliabilityStress) < 0.0001d &&
                    Math.Abs(previous.EnergyRelevance - minisector.EnergyRelevance) < 0.0001d)
                {
                    issues.Add(Warning("Minisectors.RepeatedAdjacent", "Consecutive minisectors have identical semantics.", $"Minisectors[{i}]"));
                }
            }
        }

        if (Math.Abs(previousEnd - lapLength) > 0.001d)
            issues.Add(Error("Minisectors.End", "Minisectors must cover the lap through LapLengthMeters.", $"Minisectors[{minisectors.Count - 1}].EndDistanceMeters"));

        var straightShare = minisectors
            .Where(x => x.Phase == MinisectorPhase.Straight)
            .Sum(x => x.EndDistanceMeters - x.StartDistanceMeters) / Math.Max(lapLength, 1d);
        if (straightShare is < 0.02d or > 0.85d)
            issues.Add(Warning("Minisectors.SemanticsDistribution", "Straight-line share looks implausible for a circuit layout.", nameof(document.Minisectors)));
    }

    private static void ValidateMarkers(TrackLayoutDocument document, ICollection<TrackLayoutIssue> issues)
    {
        if (document.Markers is null)
            return;

        foreach (var marker in document.Markers)
        {
            if (marker.DistanceMeters < 0d || marker.DistanceMeters > document.LapLengthMeters)
                issues.Add(Error("Markers.Bounds", "Marker distance must stay within [0, LapLengthMeters].", $"Markers[{marker.Sequence}]"));
        }
    }

    private static void ValidateBoundedValue(double value, string fieldName, int index, ICollection<TrackLayoutIssue> issues)
    {
        if (value < 0d || value > 1d)
            issues.Add(Error($"Minisectors.{fieldName}", $"{fieldName} must stay within [0,1].", $"Minisectors[{index}].{fieldName}"));
    }

    private static TrackLayoutIssue Error(string code, string message, string? path = null) =>
        new(TrackLayoutIssueSeverity.Error, code, message, path);

    private static TrackLayoutIssue Warning(string code, string message, string? path = null) =>
        new(TrackLayoutIssueSeverity.Warning, code, message, path);
}
