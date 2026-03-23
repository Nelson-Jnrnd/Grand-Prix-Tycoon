using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Tracks;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.Simulation.Drivers;
using GrandPrixTycoon.TrackLayoutTool.Infrastructure;
using GrandPrixTycoon.TrackLayoutTool.Models;
using GrandPrixTycoon.TrackLayoutTool.Services;

namespace GrandPrixTycoon.TrackLayoutTool.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    private readonly IUiDispatcher _uiDispatcher;
    private readonly WorkspacePaths _workspacePaths;
    private readonly ITrackCatalog _trackCatalog;
    private readonly ITrackLayoutSerializer _serializer;
    private readonly ITrackLayoutValidator _validator;
    private readonly ITrackLayoutNormalizer _normalizer;
    private readonly ITrackLayoutProjectionService _projectionService;
    private readonly ITrackLayoutDemandProfileBuilder _demandProfileBuilder;
    private readonly ITrackLayoutWorkspaceService _workspaceService;

    private string _variantSlug = "default-layout";
    private string _variantName = "Default Layout";
    private string _trackName = string.Empty;
    private string? _country;
    private string? _locality;
    private double _lapLengthMeters = 1000d;
    private double _startFinishDistanceMeters;
    private bool _isGeometryClosedLoop = true;
    private string? _currentFilePath;
    private string _statusMessage = string.Empty;
    private bool _hasErrors;
    private bool _isDirty;
    private Track? _selectedTrack;
    private GeometryPointEditorItem? _selectedPoint;
    private MinisectorEditorItem? _selectedMinisector;
    private TrackLayoutDocument? _previewDocument;
    private TrackLayoutAuthoringMetadata? _authoringMetadata;
    private IReadOnlyList<TrackLayoutMarker>? _markers;
    private bool _isSaving;

    public MainWindowViewModel(
        IUiDispatcher uiDispatcher,
        WorkspacePaths workspacePaths,
        ITrackCatalog trackCatalog,
        ITrackLayoutSerializer serializer,
        ITrackLayoutValidator validator,
        ITrackLayoutNormalizer normalizer,
        ITrackLayoutProjectionService projectionService,
        ITrackLayoutDemandProfileBuilder demandProfileBuilder,
        ITrackLayoutWorkspaceService workspaceService)
    {
        _uiDispatcher = uiDispatcher ?? throw new ArgumentNullException(nameof(uiDispatcher));
        _workspacePaths = workspacePaths;
        _trackCatalog = trackCatalog;
        _serializer = serializer;
        _validator = validator;
        _normalizer = normalizer;
        _projectionService = projectionService;
        _demandProfileBuilder = demandProfileBuilder;
        _workspaceService = workspaceService;

        Points.CollectionChanged += (_, _) => NotifyStateChanged();
        Minisectors.CollectionChanged += (_, _) => NotifyStateChanged();
    }

    public event EventHandler? StateChanged;

    public ObservableCollection<Track> Tracks { get; } = [];
    public ObservableCollection<GeometryPointEditorItem> Points { get; } = [];
    public ObservableCollection<MinisectorEditorItem> Minisectors { get; } = [];
    public ObservableCollection<TrackLayoutIssue> Issues { get; } = [];
    public ObservableCollection<TrackDemandSummary> DemandSummaries { get; } = [];
    public ObservableCollection<TrackLayoutProjectionPoint> ProjectionSamples { get; } = [];

    public IReadOnlyList<MinisectorPhase> AvailablePhases { get; } = Enum.GetValues<MinisectorPhase>();
    public IReadOnlyList<MinisectorSpeedClass> AvailableSpeedClasses { get; } = Enum.GetValues<MinisectorSpeedClass>();

    public string RepoRoot => _workspacePaths.RepoRoot;
    public string LayoutDirectory => _workspacePaths.LayoutDirectory;

    public Track? SelectedTrack
    {
        get => _selectedTrack;
        set
        {
            if (SetProperty(ref _selectedTrack, value))
            {
                if (value is not null)
                {
                    TrackName = value.Name;
                    Country = value.Country;
                    Locality = value.Locality;
                }

                NotifyStateChanged();
            }
        }
    }

    public string VariantSlug
    {
        get => _variantSlug;
        set
        {
            if (SetProperty(ref _variantSlug, value))
                NotifyStateChanged();
        }
    }

    public string VariantName
    {
        get => _variantName;
        set
        {
            if (SetProperty(ref _variantName, value))
                NotifyStateChanged();
        }
    }

    public string TrackName
    {
        get => _trackName;
        set
        {
            if (SetProperty(ref _trackName, value))
                NotifyStateChanged();
        }
    }

    public string? Country
    {
        get => _country;
        set
        {
            if (SetProperty(ref _country, value))
                NotifyStateChanged();
        }
    }

    public string? Locality
    {
        get => _locality;
        set
        {
            if (SetProperty(ref _locality, value))
                NotifyStateChanged();
        }
    }

    public double LapLengthMeters
    {
        get => _lapLengthMeters;
        set
        {
            if (SetProperty(ref _lapLengthMeters, value))
                NotifyStateChanged();
        }
    }

    public double StartFinishDistanceMeters
    {
        get => _startFinishDistanceMeters;
        set
        {
            if (SetProperty(ref _startFinishDistanceMeters, value))
                NotifyStateChanged();
        }
    }

    public bool IsGeometryClosedLoop
    {
        get => _isGeometryClosedLoop;
        set
        {
            if (SetProperty(ref _isGeometryClosedLoop, value))
                NotifyStateChanged();
        }
    }

    public string? CurrentFilePath
    {
        get => _currentFilePath;
        private set => SetProperty(ref _currentFilePath, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool HasErrors
    {
        get => _hasErrors;
        private set => SetProperty(ref _hasErrors, value);
    }

    public bool IsDirty
    {
        get => _isDirty;
        private set => SetProperty(ref _isDirty, value);
    }

    public GeometryPointEditorItem? SelectedPoint
    {
        get => _selectedPoint;
        set => SetProperty(ref _selectedPoint, value);
    }

    public MinisectorEditorItem? SelectedMinisector
    {
        get => _selectedMinisector;
        set => SetProperty(ref _selectedMinisector, value);
    }

    public TrackLayoutDocument? PreviewDocument
    {
        get => _previewDocument;
        private set => SetProperty(ref _previewDocument, value);
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var tracks = await _trackCatalog.GetAllAsync(ct).ConfigureAwait(false);
        await _uiDispatcher.InvokeAsync(() =>
        {
            Tracks.Clear();
            foreach (var track in tracks.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                Tracks.Add(track);

            SelectedTrack ??= Tracks.FirstOrDefault();
            if (SelectedTrack is not null)
                CreateNewLayout();
        }, ct).ConfigureAwait(false);
    }

    public void CreateNewLayout()
    {
        if (SelectedTrack is null)
        {
            StatusMessage = "Select a track before creating a layout.";
            return;
        }

        var document = _workspaceService.CreateNew(SelectedTrack, VariantSlug, VariantName);
        LoadDocument(document, null);
        StatusMessage = "Created a new layout document.";
    }

    public void DuplicateCurrentLayout(string newVariantSlug, string? newVariantName = null)
    {
        if (PreviewDocument is null)
        {
            StatusMessage = "Load or create a layout before duplicating it.";
            return;
        }

        var duplicate = _workspaceService.Duplicate(PreviewDocument, newVariantSlug, newVariantName);
        LoadDocument(duplicate, null);
        StatusMessage = "Duplicated layout into a new variant.";
    }

    public async Task OpenAsync(string path, CancellationToken ct = default)
    {
        var document = await _workspaceService.OpenAsync(path, ct).ConfigureAwait(false);
        await _uiDispatcher.InvokeAsync(() =>
        {
            LoadDocument(document, path);
            StatusMessage = $"Opened {Path.GetFileName(path)}.";
        }, ct).ConfigureAwait(false);
    }

    public async Task<bool> SaveAsync(string? path = null, CancellationToken ct = default)
    {
        if (_isSaving)
            return false;

        _isSaving = true;
        try
        {
            return await SaveCoreAsync(path, ct).ConfigureAwait(false);
        }
        finally
        {
            _isSaving = false;
        }
    }

    private async Task<bool> SaveCoreAsync(string? path, CancellationToken ct)
    {
        var (document, currentIssues) = await RefreshPreviewAsync(ct).ConfigureAwait(false);
        var saveIssues = BuildCanonicalSaveIssues(document, currentIssues);
        if (HasErrors || saveIssues.Count > 0)
        {
            if (saveIssues.Count > 0)
            {
                await _uiDispatcher.InvokeAsync(() =>
                {
                    ReplaceIssues(Issues
                        .Concat(saveIssues)
                        .DistinctBy(x => (x.Code, x.Path, x.Message))
                        .ToList());
                    HasErrors = true;
                }, ct).ConfigureAwait(false);
            }

            await _uiDispatcher.InvokeAsync(() => StatusMessage = "Fix validation errors before saving.", ct).ConfigureAwait(false);
            return false;
        }

        document = document with
        {
            AuthoringMetadata = (_authoringMetadata ?? new TrackLayoutAuthoringMetadata()) with
            {
                LastModifiedUtc = DateTimeOffset.UtcNow
            }
        };

        var targetPath = path;
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            if (!string.IsNullOrWhiteSpace(CurrentFilePath))
            {
                targetPath = CurrentFilePath;
            }
            else
            {
                targetPath = _workspaceService.GetCanonicalFilePath(_workspacePaths.LayoutDirectory, document.TrackId, document.VariantSlug);
            }
        }

        await _serializer.SaveAsync(targetPath, document, ct).ConfigureAwait(false);
        await _uiDispatcher.InvokeAsync(() =>
        {
            CurrentFilePath = targetPath;
            LoadDocument(document, targetPath);
            StatusMessage = $"Saved {Path.GetFileName(targetPath)}.";
        }, ct).ConfigureAwait(false);
        return true;
    }

    public void ImportGeometry(TrackGeometryImportResult importResult)
    {
        ArgumentNullException.ThrowIfNull(importResult);

        var importedLapLength = importResult.LapLengthMeters is > 0d
            ? importResult.LapLengthMeters.Value
            : LapLengthMeters;

        var importedMetadata = BuildImportedAuthoringMetadata(importResult);
        var importedDocument = BuildDocumentFromState() with
        {
            LapLengthMeters = importedLapLength,
            StartFinishDistanceMeters = NormalizeDistanceToLapLength(StartFinishDistanceMeters, importedLapLength),
            Geometry = new TrackLayoutGeometry
            {
                CoordinateSpace = TrackLayoutSchema.CoordinateSpaceNormalized2D,
                IsClosedLoop = importResult.IsClosedLoop,
                Points = importResult.Points
                    .OrderBy(x => x.Sequence)
                    .Select(x => new TrackLayoutPoint
                    {
                        Sequence = x.Sequence,
                        X = x.X,
                        Y = x.Y,
                        DistanceMeters = 0d
                    })
                    .ToList()
            },
            AuthoringMetadata = importedMetadata
        };

        var normalizedDocument = _normalizer.Normalize(importedDocument);
        var startFinishDistance = importResult.StartFinishHint is null
            ? NormalizeDistanceToLapLength(StartFinishDistanceMeters, normalizedDocument.LapLengthMeters)
            : ResolveImportedStartFinishDistance(importResult, normalizedDocument);

        LoadDocument(normalizedDocument with
        {
            StartFinishDistanceMeters = startFinishDistance,
            AuthoringMetadata = importedMetadata
        }, CurrentFilePath);

        StatusMessage = $"Imported {importResult.Points.Count} geometry points.";
    }

    public void AddPoint(double x, double y)
    {
        var insertIndex = SelectedPoint is null ? Points.Count : Math.Min(Points.IndexOf(SelectedPoint) + 1, Points.Count);
        var item = new GeometryPointEditorItem
        {
            Sequence = insertIndex + 1,
            X = Math.Clamp(x, 0d, 1d),
            Y = Math.Clamp(y, 0d, 1d)
        };
        item.PropertyChanged += EditorItemChanged;
        Points.Insert(insertIndex, item);
        ResequencePoints();
        SelectedPoint = item;
        NotifyStateChanged();
    }

    public void DeleteSelectedPoint()
    {
        if (SelectedPoint is null || Points.Count <= 2)
            return;

        SelectedPoint.PropertyChanged -= EditorItemChanged;
        var index = Points.IndexOf(SelectedPoint);
        Points.Remove(SelectedPoint);
        ResequencePoints();
        SelectedPoint = Points.ElementAtOrDefault(Math.Max(0, index - 1));
        NotifyStateChanged();
    }

    public void AddMinisector()
    {
        var lapLength = Math.Max(LapLengthMeters, 1d);
        var start = Minisectors.LastOrDefault()?.EndDistanceMeters ?? 0d;
        var end = Minisectors.Count == 0 ? lapLength : Math.Min(lapLength, start + (lapLength * 0.1d));
        if (Minisectors.Count > 0 && Math.Abs(start - lapLength) < 0.001d)
            return;

        var item = new MinisectorEditorItem
        {
            Sequence = Minisectors.Count + 1,
            Label = $"Sector {Minisectors.Count + 1}",
            StartDistanceMeters = start,
            EndDistanceMeters = end,
            Phase = MinisectorPhase.Straight,
            SpeedClass = MinisectorSpeedClass.Medium,
            TireStress = 0.5d,
            ReliabilityStress = 0.5d,
            EnergyRelevance = 0.5d
        };
        item.PropertyChanged += EditorItemChanged;
        Minisectors.Add(item);
        SelectedMinisector = item;
        NotifyStateChanged();
    }

    public void DeleteSelectedMinisector()
    {
        if (SelectedMinisector is null || Minisectors.Count <= 1)
            return;

        var index = Minisectors.IndexOf(SelectedMinisector);
        SelectedMinisector.PropertyChanged -= EditorItemChanged;
        Minisectors.Remove(SelectedMinisector);

        for (var i = 0; i < Minisectors.Count; i++)
        {
            Minisectors[i].Sequence = i + 1;
        }

        RepairMinisectorCoverage();
        SelectedMinisector = Minisectors.ElementAtOrDefault(Math.Max(0, index - 1));
        NotifyStateChanged();
    }

    public void SplitSelectedMinisector()
    {
        if (SelectedMinisector is null)
            return;

        var index = Minisectors.IndexOf(SelectedMinisector);
        var originalEnd = SelectedMinisector.EndDistanceMeters;
        var mid = SelectedMinisector.StartDistanceMeters +
                  ((originalEnd - SelectedMinisector.StartDistanceMeters) / 2d);
        if (mid <= SelectedMinisector.StartDistanceMeters || mid >= originalEnd)
            return;

        SelectedMinisector.EndDistanceMeters = mid;
        var clone = new MinisectorEditorItem
        {
            Sequence = index + 2,
            Label = $"{SelectedMinisector.Label} B",
            StartDistanceMeters = mid,
            EndDistanceMeters = originalEnd,
            Phase = SelectedMinisector.Phase,
            SpeedClass = SelectedMinisector.SpeedClass,
            TireStress = SelectedMinisector.TireStress,
            ReliabilityStress = SelectedMinisector.ReliabilityStress,
            EnergyRelevance = SelectedMinisector.EnergyRelevance,
            Notes = SelectedMinisector.Notes
        };
        clone.PropertyChanged += EditorItemChanged;
        Minisectors.Insert(index + 1, clone);
        for (var i = 0; i < Minisectors.Count; i++)
            Minisectors[i].Sequence = i + 1;

        RepairMinisectorCoverage();
        SelectedMinisector = clone;
        NotifyStateChanged();
    }

    public void MergeSelectedMinisectorWithNext()
    {
        if (SelectedMinisector is null)
            return;

        var index = Minisectors.IndexOf(SelectedMinisector);
        if (index < 0 || index >= Minisectors.Count - 1)
            return;

        var next = Minisectors[index + 1];
        SelectedMinisector.EndDistanceMeters = next.EndDistanceMeters;
        next.PropertyChanged -= EditorItemChanged;
        Minisectors.RemoveAt(index + 1);
        for (var i = 0; i < Minisectors.Count; i++)
            Minisectors[i].Sequence = i + 1;

        NotifyStateChanged();
    }

    public void NormalizeGeometry()
    {
        var normalized = _normalizer.Normalize(BuildDocumentFromState());
        LoadDocument(normalized, CurrentFilePath);
        StatusMessage = "Geometry normalized.";
    }

    public async Task<(TrackLayoutDocument Document, List<TrackLayoutIssue> Issues)> RefreshPreviewAsync(CancellationToken ct = default)
    {
        var normalized = _normalizer.Normalize(BuildDocumentFromState());
        var validation = await _validator.ValidateAsync(normalized, ct).ConfigureAwait(false);
        var issues = validation.Issues.ToList();
        if (!normalized.Geometry.IsClosedLoop)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Geometry.OpenScaffold",
                "Geometry is still open. You can keep editing it, but canonical layout save is blocked until the loop is closed.",
                "Geometry.IsClosedLoop"));
        }

        var demandProfile = _demandProfileBuilder.Build(normalized);
        var samples = _projectionService.CreateSampleProjectionPoints(normalized);

        await _uiDispatcher.InvokeAsync(() =>
        {
            PreviewDocument = normalized;
            ReplaceIssues(issues);
            ReplaceDemandSummaries(demandProfile.DemandSummaries);
            ReplaceProjectionSamples(samples);
            HasErrors = issues.Any(x => x.Severity == TrackLayoutIssueSeverity.Error);
        }, ct).ConfigureAwait(false);

        return (normalized, issues);
    }

    public TrackLayoutDocument BuildDocumentFromState()
    {
        var trackId = SelectedTrack?.Id ?? PreviewDocument?.TrackId ?? 0;
        return new TrackLayoutDocument
        {
            LayoutId = TrackLayoutWorkspaceService.BuildLayoutId(trackId, VariantSlug),
            TrackId = trackId,
            VariantSlug = VariantSlug.Trim(),
            TrackName = TrackName.Trim(),
            VariantName = VariantName.Trim(),
            LapLengthMeters = LapLengthMeters,
            StartFinishDistanceMeters = StartFinishDistanceMeters,
            Country = Country,
            Locality = Locality,
            Geometry = new TrackLayoutGeometry
            {
                CoordinateSpace = TrackLayoutSchema.CoordinateSpaceNormalized2D,
                IsClosedLoop = IsGeometryClosedLoop,
                Points = Points.Select(x => new TrackLayoutPoint
                {
                    Sequence = x.Sequence,
                    X = x.X,
                    Y = x.Y,
                    DistanceMeters = x.DistanceMeters
                }).ToList()
            },
            Minisectors = Minisectors.Select(x => new TrackLayoutMinisector
            {
                Sequence = x.Sequence,
                Label = x.Label,
                StartDistanceMeters = x.StartDistanceMeters,
                EndDistanceMeters = x.EndDistanceMeters,
                Phase = x.Phase,
                SpeedClass = x.SpeedClass,
                TireStress = x.TireStress,
                ReliabilityStress = x.ReliabilityStress,
                EnergyRelevance = x.EnergyRelevance,
                Notes = x.Notes
            }).ToList(),
            Markers = _markers,
            AuthoringMetadata = _authoringMetadata
        };
    }

    public void SetStatus(string message) => StatusMessage = message;

    private void LoadDocument(TrackLayoutDocument document, string? path)
    {
        CurrentFilePath = path;
        _authoringMetadata = document.AuthoringMetadata;
        _markers = document.Markers;

        SelectedTrack = Tracks.FirstOrDefault(x => x.Id == document.TrackId) ?? SelectedTrack;
        VariantSlug = document.VariantSlug;
        VariantName = document.VariantName;
        TrackName = document.TrackName;
        Country = document.Country;
        Locality = document.Locality;
        LapLengthMeters = document.LapLengthMeters;
        StartFinishDistanceMeters = document.StartFinishDistanceMeters;
        IsGeometryClosedLoop = document.Geometry.IsClosedLoop;

        ResetPoints(document.Geometry.Points);
        ResetMinisectors(document.Minisectors);
        IsDirty = false;
    }

    private void ResetPoints(IReadOnlyList<TrackLayoutPoint> points)
    {
        foreach (var point in Points)
            point.PropertyChanged -= EditorItemChanged;

        Points.Clear();
        foreach (var point in points.OrderBy(x => x.Sequence))
        {
            var item = new GeometryPointEditorItem
            {
                Sequence = point.Sequence,
                X = point.X,
                Y = point.Y,
                DistanceMeters = point.DistanceMeters
            };
            item.PropertyChanged += EditorItemChanged;
            Points.Add(item);
        }

        SelectedPoint = null;
    }

    private void ResetMinisectors(IReadOnlyList<TrackLayoutMinisector> minisectors)
    {
        foreach (var minisector in Minisectors)
            minisector.PropertyChanged -= EditorItemChanged;

        Minisectors.Clear();
        foreach (var minisector in minisectors.OrderBy(x => x.Sequence))
        {
            var item = new MinisectorEditorItem
            {
                Sequence = minisector.Sequence,
                Label = minisector.Label,
                StartDistanceMeters = minisector.StartDistanceMeters,
                EndDistanceMeters = minisector.EndDistanceMeters,
                Phase = minisector.Phase,
                SpeedClass = minisector.SpeedClass,
                TireStress = minisector.TireStress,
                ReliabilityStress = minisector.ReliabilityStress,
                EnergyRelevance = minisector.EnergyRelevance,
                Notes = minisector.Notes
            };
            item.PropertyChanged += EditorItemChanged;
            Minisectors.Add(item);
        }

        SelectedMinisector = Minisectors.FirstOrDefault();
    }

    private void NotifyStateChanged()
    {
        IsDirty = true;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private TrackLayoutAuthoringMetadata BuildImportedAuthoringMetadata(TrackGeometryImportResult importResult)
    {
        var existing = _authoringMetadata ?? new TrackLayoutAuthoringMetadata();
        var sourceLine = BuildImportSource(importResult);
        return existing with
        {
            Source = string.IsNullOrWhiteSpace(sourceLine) ? existing.Source : sourceLine,
            Notes = MergeNotes(existing.Notes, importResult.Notes),
            LastModifiedUtc = DateTimeOffset.UtcNow
        };
    }

    private static string? BuildImportSource(TrackGeometryImportResult importResult)
    {
        var parts = new List<string> { importResult.SourceType.ToString() };
        if (!string.IsNullOrWhiteSpace(importResult.SourceName))
            parts.Add(importResult.SourceName.Trim());

        if (!string.IsNullOrWhiteSpace(importResult.SourceAttribution))
            parts.Add(importResult.SourceAttribution.Trim());

        return parts.Count == 0 ? null : string.Join(" | ", parts);
    }

    private static string? MergeNotes(string? existing, string? imported)
    {
        if (string.IsNullOrWhiteSpace(existing))
            return string.IsNullOrWhiteSpace(imported) ? null : imported.Trim();

        if (string.IsNullOrWhiteSpace(imported))
            return existing.Trim();

        return $"{existing.Trim()}{Environment.NewLine}{Environment.NewLine}{imported.Trim()}";
    }

    private static double NormalizeDistanceToLapLength(double distance, double lapLength)
    {
        if (lapLength <= 0d)
            return 0d;

        var normalized = distance % lapLength;
        return normalized < 0d ? normalized + lapLength : normalized;
    }

    private static double ResolveImportedStartFinishDistance(
        TrackGeometryImportResult importResult,
        TrackLayoutDocument normalizedDocument)
    {
        if (importResult.StartFinishHint is null || importResult.Points.Count == 0)
            return 0d;

        var normalizedHint = NormalizeImportHint(importResult);
        var geometryPoints = normalizedDocument.Geometry.Points
            .OrderBy(x => x.Sequence)
            .ToList();
        if (geometryPoints.Count < 2)
            return 0d;

        var bestDistance = 0d;
        var bestSquaredDistance = double.MaxValue;

        for (var i = 1; i < geometryPoints.Count; i++)
        {
            var start = geometryPoints[i - 1];
            var end = geometryPoints[i];
            var segmentDx = end.X - start.X;
            var segmentDy = end.Y - start.Y;
            var segmentLengthSquared = (segmentDx * segmentDx) + (segmentDy * segmentDy);
            var t = 0d;
            if (segmentLengthSquared > 0d)
            {
                t = ((normalizedHint.X - start.X) * segmentDx + (normalizedHint.Y - start.Y) * segmentDy) / segmentLengthSquared;
                t = Math.Clamp(t, 0d, 1d);
            }

            var projectedX = start.X + (segmentDx * t);
            var projectedY = start.Y + (segmentDy * t);
            var diffX = normalizedHint.X - projectedX;
            var diffY = normalizedHint.Y - projectedY;
            var squaredDistance = (diffX * diffX) + (diffY * diffY);

            if (squaredDistance >= bestSquaredDistance)
                continue;

            bestSquaredDistance = squaredDistance;
            bestDistance = start.DistanceMeters + ((end.DistanceMeters - start.DistanceMeters) * t);
        }

        return NormalizeDistanceToLapLength(bestDistance, normalizedDocument.LapLengthMeters);
    }

    private static TrackGeometryImportStartFinishHint NormalizeImportHint(TrackGeometryImportResult importResult)
    {
        var hint = importResult.StartFinishHint ?? new TrackGeometryImportStartFinishHint();
        var points = importResult.Points
            .OrderBy(x => x.Sequence)
            .ToList();
        if (points.Count == 0)
            return hint;

        var minX = points.Min(x => x.X);
        var maxX = points.Max(x => x.X);
        var minY = points.Min(x => x.Y);
        var maxY = points.Max(x => x.Y);
        var width = maxX - minX;
        var height = maxY - minY;
        var span = Math.Max(width, height);
        if (span <= 0d)
            span = 1d;

        var xOffset = (span - width) / 2d;
        var yOffset = (span - height) / 2d;
        return new TrackGeometryImportStartFinishHint
        {
            X = Math.Clamp(((hint.X - minX) + xOffset) / span, 0d, 1d),
            Y = Math.Clamp(((hint.Y - minY) + yOffset) / span, 0d, 1d)
        };
    }

    private void EditorItemChanged(object? sender, PropertyChangedEventArgs e) => NotifyStateChanged();

    private void ReplaceIssues(IReadOnlyList<TrackLayoutIssue> issues)
    {
        Issues.Clear();
        foreach (var issue in issues.OrderByDescending(x => x.Severity))
            Issues.Add(issue);
    }

    private void ReplaceDemandSummaries(IReadOnlyList<TrackDemandSummary> summaries)
    {
        DemandSummaries.Clear();
        foreach (var summary in summaries)
            DemandSummaries.Add(summary);
    }

    private void ReplaceProjectionSamples(IReadOnlyList<TrackLayoutProjectionPoint> samples)
    {
        ProjectionSamples.Clear();
        foreach (var sample in samples)
            ProjectionSamples.Add(sample);
    }

    private void ResequencePoints()
    {
        for (var i = 0; i < Points.Count; i++)
            Points[i].Sequence = i + 1;
    }

    private void RepairMinisectorCoverage()
    {
        var currentStart = 0d;
        for (var i = 0; i < Minisectors.Count; i++)
        {
            var minisector = Minisectors[i];
            minisector.StartDistanceMeters = currentStart;
            var targetEnd = i == Minisectors.Count - 1
                ? LapLengthMeters
                : Math.Max(currentStart + 1d, minisector.EndDistanceMeters);
            minisector.EndDistanceMeters = Math.Min(LapLengthMeters, targetEnd);
            currentStart = minisector.EndDistanceMeters;
        }
    }

    private static List<TrackLayoutIssue> BuildCanonicalSaveIssues(
        TrackLayoutDocument document,
        IEnumerable<TrackLayoutIssue> currentIssues)
    {
        var issues = new List<TrackLayoutIssue>();
        if (!document.Geometry.IsClosedLoop)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Error,
                "Geometry.OpenScaffold.SaveBlocked",
                "Canonical authored layout JSON cannot be saved while geometry is still open.",
                "Geometry.IsClosedLoop"));
        }

        if (currentIssues.Any(x => string.Equals(x.Code, "Geometry.SelfCrossing", StringComparison.Ordinal)))
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Error,
                "Geometry.SelfCrossing.SaveBlocked",
                "Canonical authored layout JSON cannot be saved while geometry self-crosses.",
                "Geometry.Points"));
        }

        return issues;
    }
}
