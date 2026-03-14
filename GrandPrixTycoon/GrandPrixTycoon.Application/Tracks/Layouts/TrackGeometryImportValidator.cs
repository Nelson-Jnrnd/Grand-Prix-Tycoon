namespace GrandPrixTycoon.Application.Tracks.Layouts;

public sealed class TrackGeometryImportValidator : ITrackGeometryImportValidator
{
    public Task<TrackGeometryImportValidationResult> ValidateAsync(
        TrackGeometryImportDocument document,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var issues = new List<TrackLayoutIssue>();

        if (document.SchemaVersion != TrackGeometryImportSchema.CurrentVersion)
        {
            issues.Add(Error(
                "Import.SchemaVersion",
                $"SchemaVersion must be {TrackGeometryImportSchema.CurrentVersion}.",
                nameof(document.SchemaVersion)));
        }

        var points = document.Points
            .OrderBy(x => x.Sequence)
            .ToList();

        if (points.Count < 2)
        {
            issues.Add(Error(
                "Import.Points.Count",
                "At least two imported points are required.",
                nameof(document.Points)));
        }

        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            {
                issues.Add(Error(
                    "Import.Points.Numeric",
                    "Imported point coordinates must be finite numbers.",
                    $"Points[{i}]"));
                continue;
            }

            if (point.Sequence <= 0)
            {
                issues.Add(Error(
                    "Import.Points.Sequence",
                    "Imported point sequence must be positive.",
                    $"Points[{i}].Sequence"));
            }

            if (document.CoordinateSpace == TrackGeometryImportCoordinateSpace.Normalized2D &&
                (point.X < 0d || point.X > 1d || point.Y < 0d || point.Y > 1d))
            {
                issues.Add(Error(
                    "Import.Points.Bounds",
                    "Normalized2D imported points must stay within [0,1].",
                    $"Points[{i}]"));
            }

            if (document.CoordinateSpace == TrackGeometryImportCoordinateSpace.ImagePixels &&
                (point.X < 0d || point.Y < 0d))
            {
                issues.Add(Warning(
                    "Import.Points.NegativePixels",
                    "ImagePixels import contains negative coordinates.",
                    $"Points[{i}]"));
            }

            if (i > 0 && points[i - 1].Sequence >= point.Sequence)
            {
                issues.Add(Error(
                    "Import.Points.Order",
                    "Imported points must be in strictly increasing sequence order.",
                    $"Points[{i}].Sequence"));
            }
        }

        if (document.LapLengthMeters is <= 0d)
        {
            issues.Add(Warning(
                "Import.LapLength.Missing",
                "Lap length hint is missing or non-positive; the current layout lap length will be retained until reviewed.",
                nameof(document.LapLengthMeters)));
        }

        if (document.StartFinishHint is null)
        {
            issues.Add(Warning(
                "Import.StartFinish.Missing",
                "Start/finish hint is missing; the current layout start/finish distance will be retained.",
                nameof(document.StartFinishHint)));
        }
        else if (!double.IsFinite(document.StartFinishHint.X) || !double.IsFinite(document.StartFinishHint.Y))
        {
            issues.Add(Error(
                "Import.StartFinish.Numeric",
                "Start/finish hint coordinates must be finite numbers.",
                nameof(document.StartFinishHint)));
        }

        if (points.Count > 2000)
        {
            issues.Add(Warning(
                "Import.Points.Dense",
                "Imported geometry contains a very high point count and may need simplification.",
                nameof(document.Points)));
        }

        return Task.FromResult(new TrackGeometryImportValidationResult(issues));
    }

    private static TrackLayoutIssue Error(string code, string message, string? path = null) =>
        new(TrackLayoutIssueSeverity.Error, code, message, path);

    private static TrackLayoutIssue Warning(string code, string message, string? path = null) =>
        new(TrackLayoutIssueSeverity.Warning, code, message, path);
}
