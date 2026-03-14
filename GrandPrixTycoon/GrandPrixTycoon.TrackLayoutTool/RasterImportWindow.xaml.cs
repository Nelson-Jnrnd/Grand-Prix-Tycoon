using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.TrackLayoutTool.Infrastructure;
using GrandPrixTycoon.TrackLayoutTool.Services;

namespace GrandPrixTycoon.TrackLayoutTool;

public partial class RasterImportWindow : Window
{
    private enum PreviewInteractionMode
    {
        StartFinishHint,
        SelectCleanupPoint
    }

    private sealed class RasterImportViewModel : ObservableObject
    {
        private string _sourcePath = string.Empty;
        private TrackGeometryRasterExtractionMode _extractionMode;
        private TrackGeometryImportLoopDirection _preferredLoopDirection;
        private PreviewInteractionMode _previewMode;
        private bool _invertColors;
        private bool _allowOpenScaffold;
        private double _threshold = 0.5d;
        private double _brightnessScale = 1d;
        private string _cropLeft = "0";
        private string _cropTop = "0";
        private string? _cropWidth;
        private string? _cropHeight;
        private double _rotationDegrees;
        private string? _sourceName;
        private string? _sourceAttribution;
        private string? _lapLengthText;
        private string? _notes;
        private string _previewSummary = "Preview not generated yet.";
        private string _statusMessage = string.Empty;
        private string _selectionSummary = "No cleanup points selected.";

        public IReadOnlyList<TrackGeometryRasterExtractionMode> ExtractionModes { get; } =
            Enum.GetValues<TrackGeometryRasterExtractionMode>();

        public IReadOnlyList<TrackGeometryImportLoopDirection> LoopDirections { get; } =
            Enum.GetValues<TrackGeometryImportLoopDirection>();

        public IReadOnlyList<PreviewInteractionMode> PreviewModes { get; } =
            Enum.GetValues<PreviewInteractionMode>();

        public ObservableCollection<TrackLayoutIssue> Issues { get; } = [];
        public ObservableCollection<TrackGeometryImportPoint> EditablePoints { get; } = [];

        public string SourcePath
        {
            get => _sourcePath;
            set => SetProperty(ref _sourcePath, value);
        }

        public TrackGeometryRasterExtractionMode ExtractionMode
        {
            get => _extractionMode;
            set => SetProperty(ref _extractionMode, value);
        }

        public TrackGeometryImportLoopDirection PreferredLoopDirection
        {
            get => _preferredLoopDirection;
            set => SetProperty(ref _preferredLoopDirection, value);
        }

        public PreviewInteractionMode PreviewMode
        {
            get => _previewMode;
            set => SetProperty(ref _previewMode, value);
        }

        public bool InvertColors
        {
            get => _invertColors;
            set => SetProperty(ref _invertColors, value);
        }

        public bool AllowOpenScaffold
        {
            get => _allowOpenScaffold;
            set => SetProperty(ref _allowOpenScaffold, value);
        }

        public double Threshold
        {
            get => _threshold;
            set => SetProperty(ref _threshold, value);
        }

        public double BrightnessScale
        {
            get => _brightnessScale;
            set => SetProperty(ref _brightnessScale, value);
        }

        public string CropLeft
        {
            get => _cropLeft;
            set => SetProperty(ref _cropLeft, value);
        }

        public string CropTop
        {
            get => _cropTop;
            set => SetProperty(ref _cropTop, value);
        }

        public string? CropWidth
        {
            get => _cropWidth;
            set => SetProperty(ref _cropWidth, value);
        }

        public string? CropHeight
        {
            get => _cropHeight;
            set => SetProperty(ref _cropHeight, value);
        }

        public double RotationDegrees
        {
            get => _rotationDegrees;
            set
            {
                if (SetProperty(ref _rotationDegrees, value))
                    OnPropertyChanged(nameof(RotationLabel));
            }
        }

        public string RotationLabel => $"{((RotationDegrees % 360d) + 360d) % 360d:0} deg";

        public string? SourceName
        {
            get => _sourceName;
            set => SetProperty(ref _sourceName, value);
        }

        public string? SourceAttribution
        {
            get => _sourceAttribution;
            set => SetProperty(ref _sourceAttribution, value);
        }

        public string? LapLengthText
        {
            get => _lapLengthText;
            set => SetProperty(ref _lapLengthText, value);
        }

        public string? Notes
        {
            get => _notes;
            set => SetProperty(ref _notes, value);
        }

        public string PreviewSummary
        {
            get => _previewSummary;
            set => SetProperty(ref _previewSummary, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public string SelectionSummary
        {
            get => _selectionSummary;
            set => SetProperty(ref _selectionSummary, value);
        }
    }

    private readonly RasterImportReviewState _reviewState;
    private readonly RasterImportViewModel _viewModel;
    private readonly List<string> _manualCleanupNotes = [];
    private RasterImportPreviewState? _previewState;
    private TrackGeometryImportStartFinishHint? _startFinishHint;

    public RasterImportWindow(
        string path,
        RasterImportReviewState reviewState)
    {
        _reviewState = reviewState ?? throw new ArgumentNullException(nameof(reviewState));
        _viewModel = new RasterImportViewModel
        {
            SourcePath = path,
            SourceName = System.IO.Path.GetFileNameWithoutExtension(path),
            Notes = "Raster-extracted scaffold. Review geometry before saving authored layout."
        };

        InitializeComponent();
        DataContext = _viewModel;
        Loaded += RasterImportWindow_Loaded;
    }

    public TrackGeometryImportResult? AcceptedImportResult { get; private set; }

    private async void RasterImportWindow_Loaded(object sender, RoutedEventArgs e) =>
        await RefreshPreviewAsync();

    private async void RegenerateButton_Click(object sender, RoutedEventArgs e) =>
        await RefreshPreviewAsync();

    private async void RotateLeftButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RotationDegrees -= 90d;
        await RefreshPreviewAsync();
    }

    private async void RotateRightButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RotationDegrees += 90d;
        await RefreshPreviewAsync();
    }

    private void ClearStartFinishButton_Click(object sender, RoutedEventArgs e)
    {
        _startFinishHint = null;
        RenderPreview();
    }

    private void EditablePointsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateSelectionSummary();
        RenderPreview();
    }

    private void PreviewImage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_previewState is null || PreviewImage.Source is not BitmapSource bitmapSource)
            return;

        var click = e.GetPosition(PreviewImage);
        if (_viewModel.PreviewMode == PreviewInteractionMode.StartFinishHint)
        {
            var scaleX = bitmapSource.PixelWidth / Math.Max(1d, PreviewImage.ActualWidth);
            var scaleY = bitmapSource.PixelHeight / Math.Max(1d, PreviewImage.ActualHeight);
            _startFinishHint = new TrackGeometryImportStartFinishHint
            {
                X = Math.Clamp(click.X * scaleX, 0d, bitmapSource.PixelWidth - 1d),
                Y = Math.Clamp(click.Y * scaleY, 0d, bitmapSource.PixelHeight - 1d)
            };

            RenderPreview();
            return;
        }

        var nearestPoint = FindNearestPoint(click, bitmapSource);
        if (nearestPoint is null)
            return;

        EditablePointsList.SelectedItem = nearestPoint;
        EditablePointsList.ScrollIntoView(nearestPoint);
        UpdateSelectionSummary();
        RenderPreview();
    }

    private void RemoveSelectedRangeButton_Click(object sender, RoutedEventArgs e)
    {
        var selectedIndexes = GetSelectedPointIndices();
        if (_previewState is null || selectedIndexes.Count < 2)
            return;

        ApplyEditedPreview(preview => _reviewState.RemoveSelectedRange(
            BuildRequest(),
            preview,
            selectedIndexes.Min(),
            selectedIndexes.Max(),
            _startFinishHint,
            NormalizeNullable(_viewModel.SourceName),
            NormalizeNullable(_viewModel.SourceAttribution),
            NormalizeNullable(_viewModel.Notes),
            ParseNullableDouble(_viewModel.LapLengthText)));

        AppendCleanupNote($"Removed selected geometry range ({selectedIndexes.Min() + 1}-{selectedIndexes.Max() + 1}).");
    }

    private void DeleteSelectedPointsButton_Click(object sender, RoutedEventArgs e)
    {
        var selectedIndexes = GetSelectedPointIndices();
        if (_previewState is null || selectedIndexes.Count == 0)
            return;

        ApplyEditedPreview(preview => _reviewState.DeleteSelectedPoints(
            BuildRequest(),
            preview,
            selectedIndexes,
            _startFinishHint,
            NormalizeNullable(_viewModel.SourceName),
            NormalizeNullable(_viewModel.SourceAttribution),
            NormalizeNullable(_viewModel.Notes),
            ParseNullableDouble(_viewModel.LapLengthText)));

        AppendCleanupNote($"Deleted {selectedIndexes.Count} selected cleanup point(s).");
    }

    private void DeleteTailButton_Click(object sender, RoutedEventArgs e)
    {
        var selectedIndexes = GetSelectedPointIndices();
        if (_previewState is null || selectedIndexes.Count != 1 || _previewState.ImportResult.IsClosedLoop)
            return;

        ApplyEditedPreview(preview => _reviewState.DeleteTailToNearestEndpoint(
            BuildRequest(),
            preview,
            selectedIndexes[0],
            _startFinishHint,
            NormalizeNullable(_viewModel.SourceName),
            NormalizeNullable(_viewModel.SourceAttribution),
            NormalizeNullable(_viewModel.Notes),
            ParseNullableDouble(_viewModel.LapLengthText)));

        AppendCleanupNote($"Trimmed the open scaffold tail using point {selectedIndexes[0] + 1} as the new endpoint.");
    }

    private void CloseLoopButton_Click(object sender, RoutedEventArgs e)
    {
        if (_previewState is null || _previewState.ImportResult.IsClosedLoop)
            return;

        ApplyEditedPreview(preview => _reviewState.CloseLoop(
            BuildRequest(),
            preview,
            _startFinishHint,
            NormalizeNullable(_viewModel.SourceName),
            NormalizeNullable(_viewModel.SourceAttribution),
            NormalizeNullable(_viewModel.Notes),
            ParseNullableDouble(_viewModel.LapLengthText)));

        AppendCleanupNote("Explicitly closed the scaffold loop during raster review.");
    }

    private void AcceptButton_Click(object sender, RoutedEventArgs e)
    {
        var preview = _previewState;
        if (preview is null)
            return;

        var errors = preview.ImportResult.Issues
            .Where(x => x.Severity == TrackLayoutIssueSeverity.Error)
            .ToList();
        if (errors.Count > 0)
        {
            MessageBox.Show(
                this,
                "Fix raster extraction errors before accepting the import.",
                Title,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        AcceptedImportResult = preview.ImportResult with
        {
            Notes = BuildImportNotes(preview.ImportResult.Notes)
        };

        DialogResult = true;
        Close();
    }

    private async Task<RasterImportPreviewState?> RefreshPreviewAsync()
    {
        try
        {
            _manualCleanupNotes.Clear();
            EditablePointsList.SelectedItems.Clear();

            var request = BuildRequest();
            var preview = _reviewState.Refresh(
                request,
                _startFinishHint,
                NormalizeNullable(_viewModel.SourceName),
                NormalizeNullable(_viewModel.SourceAttribution),
                NormalizeNullable(_viewModel.Notes),
                ParseNullableDouble(_viewModel.LapLengthText));

            SetPreviewState(preview);
            return preview;
        }
        catch (Exception ex)
        {
            _previewState = null;
            ReplaceIssues([new TrackLayoutIssue(TrackLayoutIssueSeverity.Error, "Raster.Refresh.Failed", ex.Message)]);
            _viewModel.PreviewSummary = "Preview unavailable.";
            _viewModel.StatusMessage = $"Raster import failed: {ex.Message}";
            _viewModel.SelectionSummary = "No cleanup points selected.";
            RenderPreview();
            return null;
        }
    }

    private void ApplyEditedPreview(Func<RasterImportPreviewState, RasterImportPreviewState> edit)
    {
        if (_previewState is null)
            return;

        var updated = edit(_previewState);
        EditablePointsList.SelectedItems.Clear();
        SetPreviewState(updated);
    }

    private void SetPreviewState(RasterImportPreviewState preview)
    {
        _previewState = preview;
        SyncEditablePoints(preview.ImportResult.Points);
        ReplaceIssues(preview.ImportResult.Issues);
        _viewModel.PreviewSummary =
            $"Processed image: {preview.ProcessedImage.Width}x{preview.ProcessedImage.Height}px. " +
            $"Candidate points: {preview.Candidate.Points.Count}. Imported points after simplification: {preview.ImportResult.Points.Count}.";
        _viewModel.StatusMessage = preview.ImportResult.Issues.Any(x => x.Severity == TrackLayoutIssueSeverity.Error)
            ? "Raster extraction has blocking issues."
            : preview.ImportResult.IsClosedLoop
                ? "Raster extraction candidate ready for review."
                : "Open scaffold accepted for further cleanup. Canonical save remains blocked until the loop is closed.";
        UpdateSelectionSummary();
        RenderPreview();
    }

    private TrackGeometryRasterImportRequest BuildRequest() =>
        new()
        {
            SourcePath = _viewModel.SourcePath,
            ExtractionMode = _viewModel.ExtractionMode,
            PreferredLoopDirection = _viewModel.PreferredLoopDirection,
            AllowOpenScaffold = _viewModel.AllowOpenScaffold,
            Preprocess = new TrackGeometryRasterPreprocessOptions
            {
                CropLeft = ParseInt(_viewModel.CropLeft),
                CropTop = ParseInt(_viewModel.CropTop),
                CropWidth = ParseNullableInt(_viewModel.CropWidth),
                CropHeight = ParseNullableInt(_viewModel.CropHeight),
                RotationDegrees = _viewModel.RotationDegrees,
                InvertColors = _viewModel.InvertColors,
                Threshold = _viewModel.Threshold,
                BrightnessScale = _viewModel.BrightnessScale
            }
        };

    private void RenderPreview()
    {
        OverlayCanvas.Children.Clear();
        if (_previewState is null)
        {
            PreviewImage.Source = null;
            return;
        }

        PreviewImage.Source = _previewState.ProcessedImage.PreviewImage;
        OverlayCanvas.Width = _previewState.ProcessedImage.Width;
        OverlayCanvas.Height = _previewState.ProcessedImage.Height;

        if (_previewState.ImportResult.Points.Count >= 2)
        {
            var polyline = new Polyline
            {
                Stroke = _previewState.ImportResult.IsClosedLoop ? Brushes.DeepSkyBlue : Brushes.Orange,
                StrokeThickness = 2d,
                Opacity = 0.9d
            };

            foreach (var point in _previewState.ImportResult.Points)
                polyline.Points.Add(new Point(point.X, point.Y));

            OverlayCanvas.Children.Add(polyline);
        }

        DrawSelectedCleanupPoints();

        if (_startFinishHint is not null)
        {
            var marker = new Ellipse
            {
                Width = 10d,
                Height = 10d,
                Fill = Brushes.LimeGreen,
                Stroke = Brushes.Black,
                StrokeThickness = 1d
            };
            Canvas.SetLeft(marker, _startFinishHint.X - 5d);
            Canvas.SetTop(marker, _startFinishHint.Y - 5d);
            OverlayCanvas.Children.Add(marker);
        }
    }

    private void DrawSelectedCleanupPoints()
    {
        if (_previewState is null)
            return;

        foreach (var index in GetSelectedPointIndices())
        {
            if (index < 0 || index >= _previewState.ImportResult.Points.Count)
                continue;

            var point = _previewState.ImportResult.Points[index];
            var marker = new Ellipse
            {
                Width = 12d,
                Height = 12d,
                Fill = Brushes.OrangeRed,
                Stroke = Brushes.White,
                StrokeThickness = 1.5d
            };
            Canvas.SetLeft(marker, point.X - 6d);
            Canvas.SetTop(marker, point.Y - 6d);
            OverlayCanvas.Children.Add(marker);
        }
    }

    private void SyncEditablePoints(IReadOnlyList<TrackGeometryImportPoint> points)
    {
        _viewModel.EditablePoints.Clear();
        foreach (var point in points.OrderBy(x => x.Sequence))
            _viewModel.EditablePoints.Add(point);
    }

    private void ReplaceIssues(IReadOnlyList<TrackLayoutIssue> issues)
    {
        _viewModel.Issues.Clear();
        foreach (var issue in issues.OrderByDescending(x => x.Severity))
            _viewModel.Issues.Add(issue);
    }

    private void UpdateSelectionSummary()
    {
        var selectedIndexes = GetSelectedPointIndices();
        _viewModel.SelectionSummary = selectedIndexes.Count switch
        {
            0 => "No cleanup points selected.",
            1 => $"Selected cleanup point: {selectedIndexes[0] + 1}.",
            _ => $"Selected cleanup range: {selectedIndexes.Min() + 1}-{selectedIndexes.Max() + 1}."
        };
    }

    private List<int> GetSelectedPointIndices() =>
        EditablePointsList.SelectedItems
            .OfType<TrackGeometryImportPoint>()
            .Select(item => item.Sequence - 1)
            .OrderBy(index => index)
            .ToList();

    private TrackGeometryImportPoint? FindNearestPoint(Point click, BitmapSource bitmapSource)
    {
        if (_previewState is null || _previewState.ImportResult.Points.Count == 0)
            return null;

        var scaleX = bitmapSource.PixelWidth / Math.Max(1d, PreviewImage.ActualWidth);
        var scaleY = bitmapSource.PixelHeight / Math.Max(1d, PreviewImage.ActualHeight);
        var imagePoint = new Point(click.X * scaleX, click.Y * scaleY);

        return _previewState.ImportResult.Points
            .OrderBy(point =>
            {
                var dx = point.X - imagePoint.X;
                var dy = point.Y - imagePoint.Y;
                return (dx * dx) + (dy * dy);
            })
            .FirstOrDefault();
    }

    private void AppendCleanupNote(string note)
    {
        _manualCleanupNotes.Add(note);
        _viewModel.StatusMessage = note;
    }

    private string BuildImportNotes(string? existing)
    {
        var notes = new List<string>();
        if (!string.IsNullOrWhiteSpace(existing))
            notes.Add(existing.Trim());

        notes.Add($"Raster import settings: mode={_viewModel.ExtractionMode}, rotation={_viewModel.RotationLabel}, threshold={_viewModel.Threshold:F2}, brightness={_viewModel.BrightnessScale:F2}, invert={_viewModel.InvertColors}.");

        if (_manualCleanupNotes.Count > 0)
            notes.Add($"Review cleanup actions:{Environment.NewLine}- {string.Join(Environment.NewLine + "- ", _manualCleanupNotes)}");

        return string.Join($"{Environment.NewLine}{Environment.NewLine}", notes);
    }

    private static int ParseInt(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return 0;

        return int.Parse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    private static int? ParseNullableInt(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        return int.Parse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    private static double? ParseNullableDouble(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        return double.Parse(raw, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private static string? NormalizeNullable(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
