using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Tracks;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.TrackLayoutTool.Infrastructure;
using GrandPrixTycoon.TrackLayoutTool.Models;
using GrandPrixTycoon.TrackLayoutTool.Services;

namespace GrandPrixTycoon.TrackLayoutTool.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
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

    public MainWindowViewModel(
        WorkspacePaths workspacePaths,
        ITrackCatalog trackCatalog,
        ITrackLayoutSerializer serializer,
        ITrackLayoutValidator validator,
        ITrackLayoutNormalizer normalizer,
        ITrackLayoutProjectionService projectionService,
        ITrackLayoutDemandProfileBuilder demandProfileBuilder,
        ITrackLayoutWorkspaceService workspaceService)
    {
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
        Tracks.Clear();
        foreach (var track in tracks.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            Tracks.Add(track);

        SelectedTrack ??= Tracks.FirstOrDefault();
        if (SelectedTrack is not null)
            CreateNewLayout();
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
        LoadDocument(document, path);
        StatusMessage = $"Opened {Path.GetFileName(path)}.";
    }

    public async Task<bool> SaveAsync(string? path = null, CancellationToken ct = default)
    {
        var document = await RefreshPreviewAsync(ct).ConfigureAwait(false);
        if (HasErrors)
        {
            StatusMessage = "Fix validation errors before saving.";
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
        CurrentFilePath = targetPath;
        LoadDocument(document, targetPath);
        StatusMessage = $"Saved {Path.GetFileName(targetPath)}.";
        return true;
    }

    public void ImportGeometry(IReadOnlyList<(double X, double Y)> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        Points.Clear();
        var index = 1;
        foreach (var (x, y) in points)
        {
            var item = new GeometryPointEditorItem
            {
                Sequence = index++,
                X = x,
                Y = y
            };
            item.PropertyChanged += EditorItemChanged;
            Points.Add(item);
        }

        SelectedPoint = Points.FirstOrDefault();
        NotifyStateChanged();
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

    public async Task<TrackLayoutDocument> RefreshPreviewAsync(CancellationToken ct = default)
    {
        var normalized = _normalizer.Normalize(BuildDocumentFromState());
        var validation = await _validator.ValidateAsync(normalized, ct).ConfigureAwait(false);
        var demandProfile = _demandProfileBuilder.Build(normalized);
        var samples = _projectionService.CreateSampleProjectionPoints(normalized);

        PreviewDocument = normalized;
        ReplaceIssues(validation.Issues);
        ReplaceDemandSummaries(demandProfile.DemandSummaries);
        ReplaceProjectionSamples(samples);
        HasErrors = validation.HasErrors;
        return normalized;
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
                IsClosedLoop = true,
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

        SelectedPoint = Points.FirstOrDefault();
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
}
