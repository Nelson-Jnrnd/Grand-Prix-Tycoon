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
        SelectCleanupPoint,
        AddPoint,
        DragPoint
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
        private TrackGeometryRasterForegroundPolarity _foregroundPolarity = TrackGeometryRasterForegroundPolarity.Auto;
        private byte _alphaThreshold = 16;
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
        private string _previewInstruction = "Click preview to set start/finish.";
        private double _smoothingStrength;

        public IReadOnlyList<TrackGeometryRasterExtractionMode> ExtractionModes { get; } =
            Enum.GetValues<TrackGeometryRasterExtractionMode>();

        public IReadOnlyList<TrackGeometryRasterForegroundPolarity> ForegroundPolarities { get; } =
            Enum.GetValues<TrackGeometryRasterForegroundPolarity>();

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

        public TrackGeometryRasterForegroundPolarity ForegroundPolarity
        {
            get => _foregroundPolarity;
            set => SetProperty(ref _foregroundPolarity, value);
        }

        public byte AlphaThreshold
        {
            get => _alphaThreshold;
            set => SetProperty(ref _alphaThreshold, value);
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

        public string PreviewInstruction
        {
            get => _previewInstruction;
            set => SetProperty(ref _previewInstruction, value);
        }

        public double SmoothingStrength
        {
            get => _smoothingStrength;
            set
            {
                if (SetProperty(ref _smoothingStrength, value))
                    OnPropertyChanged(nameof(SmoothingStrengthLabel));
            }
        }

        public string SmoothingStrengthLabel =>
            SmoothingStrength <= 0.001d
                ? "Off"
                : SmoothingStrength.ToString("0.00", CultureInfo.InvariantCulture);
    }

    private readonly RasterImportReviewState _reviewState;
    private readonly RasterImportViewModel _viewModel;
    private readonly List<string> _manualCleanupNotes = [];
    private RasterImportPreviewState? _previewState;
    private RasterImportPreviewState? _smoothingBasePreviewState;
    private TrackGeometryImportStartFinishHint? _startFinishHint;
    private int? _draggingPointIndex;
    private Point? _draggingPointPosition;
    private bool _suppressSelectionChanged;
    private bool _suppressSmoothingValueChanged;
    private const double PreviewPointSelectionRadius = 16d;

    public RasterImportWindow(
        string path,
        RasterImportReviewState reviewState)
    {
        _reviewState = reviewState ?? throw new ArgumentNullException(nameof(reviewState));
        _viewModel = new RasterImportViewModel
        {
            SourcePath = path,
            SourceName = System.IO.Path.GetFileNameWithoutExtension(path),
            Notes = "Raster-extracted scaffold. Review geometry before saving authored layout.",
            PreviewMode = PreviewInteractionMode.StartFinishHint
        };

        InitializeComponent();
        DataContext = _viewModel;
        Loaded += RasterImportWindow_Loaded;
        _viewModel.PropertyChanged += RasterImportViewModel_PropertyChanged;
    }

    public TrackGeometryImportResult? AcceptedImportResult { get; private set; }

    private async void RasterImportWindow_Loaded(object sender, RoutedEventArgs e) =>
        await RefreshPreviewAsync();

    private void RasterImportViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RasterImportViewModel.PreviewMode))
        {
            _viewModel.PreviewInstruction = BuildPreviewInstruction(_viewModel.PreviewMode);
            RenderPreview();
        }
    }

    private async void RegenerateButton_Click(object sender, RoutedEventArgs e) =>
        await RefreshPreviewAsync();

    private async void TryOppositePolarityButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ForegroundPolarity = _viewModel.ForegroundPolarity switch
        {
            TrackGeometryRasterForegroundPolarity.Auto => TrackGeometryRasterForegroundPolarity.LightForeground,
            TrackGeometryRasterForegroundPolarity.LightForeground => TrackGeometryRasterForegroundPolarity.DarkForeground,
            _ => TrackGeometryRasterForegroundPolarity.LightForeground
        };

        await RefreshPreviewAsync();
    }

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
        if (_suppressSelectionChanged)
            return;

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
            var imagePoint = ToImagePoint(click, bitmapSource);
            _startFinishHint = new TrackGeometryImportStartFinishHint
            {
                X = imagePoint.X,
                Y = imagePoint.Y
            };

            RenderPreview();
            return;
        }

        if (_viewModel.PreviewMode == PreviewInteractionMode.AddPoint)
        {
            ClearSmoothingPreviewIfActive();
            InsertPointFromPreviewClick(click, bitmapSource);
            return;
        }

        if (_viewModel.PreviewMode == PreviewInteractionMode.DragPoint)
        {
            ClearSmoothingPreviewIfActive();
            var nearestIndex = FindNearestPointIndex(click, bitmapSource, PreviewPointSelectionRadius);
            if (nearestIndex is null)
                return;

            SetSelectedPointIndexes([nearestIndex.Value]);
            _draggingPointIndex = nearestIndex.Value;
            PreviewImage.CaptureMouse();
            RenderPreview();
            return;
        }

        SelectPointFromPreview(click, bitmapSource);
    }

    private void PreviewImage_MouseMove(object sender, MouseEventArgs e)
    {
        if (_draggingPointIndex is null || _previewState is null || PreviewImage.Source is not BitmapSource bitmapSource)
            return;

        var imagePoint = ToImagePoint(e.GetPosition(PreviewImage), bitmapSource);
        _draggingPointPosition = imagePoint;
        ApplyPreviewDrag(
            _reviewState.PreviewMovePoint(
                _previewState,
                _draggingPointIndex.Value,
                new TrackGeometryImportPoint
                {
                    Sequence = _draggingPointIndex.Value + 1,
                    X = imagePoint.X,
                    Y = imagePoint.Y
                }));
    }

    private void PreviewImage_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_draggingPointIndex is null)
            return;

        if (_draggingPointPosition is not null && _previewState is not null)
        {
            ApplyEditedPreview(
                preview => _reviewState.MovePoint(
                    BuildRequest(),
                    preview,
                    _draggingPointIndex.Value,
                    new TrackGeometryImportPoint
                    {
                        Sequence = _draggingPointIndex.Value + 1,
                        X = _draggingPointPosition.Value.X,
                        Y = _draggingPointPosition.Value.Y
                    },
                    _startFinishHint,
                    NormalizeNullable(_viewModel.SourceName),
                    NormalizeNullable(_viewModel.SourceAttribution),
                    NormalizeNullable(_viewModel.Notes),
                    ParseNullableDouble(_viewModel.LapLengthText)),
                [_draggingPointIndex.Value]);
        }

        AppendCleanupNote($"Moved cleanup point {_draggingPointIndex.Value + 1} in the raster preview.");
        _draggingPointIndex = null;
        _draggingPointPosition = null;
        PreviewImage.ReleaseMouseCapture();
        UpdateSelectionSummary();
        RenderPreview();
    }

    private void RemoveSelectedRangeButton_Click(object sender, RoutedEventArgs e)
    {
        var selectedIndexes = GetSelectedPointIndices();
        if (_previewState is null || selectedIndexes.Count < 2)
            return;

        ClearSmoothingPreviewIfActive();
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

        ClearSmoothingPreviewIfActive();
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

        ClearSmoothingPreviewIfActive();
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

        ClearSmoothingPreviewIfActive();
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

        if (_smoothingBasePreviewState is not null && _viewModel.SmoothingStrength > 0d)
        {
            MessageBox.Show(
                this,
                "Apply or reset the smoothing preview before accepting the import.",
                Title,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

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
            ClearPreviewSelection();
            _draggingPointIndex = null;
            _draggingPointPosition = null;
            _smoothingBasePreviewState = null;
            SetSmoothingStrength(0d);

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

    private void ApplyEditedPreview(
        Func<RasterImportPreviewState, RasterImportPreviewState> edit,
        IReadOnlyCollection<int>? selectedIndexes = null)
    {
        if (_previewState is null)
            return;

        var updated = edit(_previewState);
        SetPreviewState(updated, selectedIndexes);
    }

    private void ApplyPreviewDrag(RasterImportPreviewState preview)
    {
        _previewState = preview;
        RenderPreview();
    }

    private void SetPreviewState(RasterImportPreviewState preview, IReadOnlyCollection<int>? selectedIndexes = null)
    {
        _previewState = preview;
        SyncEditablePoints(preview.ImportResult.Points);
        if (selectedIndexes is not null)
            SetSelectedPointIndexes(selectedIndexes);
        ReplaceIssues(preview.ImportResult.Issues);
        _viewModel.PreviewSummary =
            $"Processed image: {preview.ProcessedImage.Width}x{preview.ProcessedImage.Height}px. " +
            $"mode={_viewModel.ExtractionMode}, polarity={preview.ProcessedImage.AppliedForegroundPolarity}, alphaMask={preview.ProcessedImage.AlphaMaskApplied}, transparent={preview.ProcessedImage.TransparentPixelRatio:P0}. " +
            $"components={preview.Candidate.Diagnostics.CandidateComponentCount}, selectedPixels={preview.Candidate.Diagnostics.SelectedComponentPixelCount}, borderTouch={preview.Candidate.Diagnostics.SelectedComponentBorderTouchRatio:P0}, bounds={preview.Candidate.Diagnostics.SelectedComponentBoundingBoxCoverage:P0}. " +
            $"family={preview.Candidate.Diagnostics.ExtractionFamily}, medialPixels={preview.Candidate.Diagnostics.MedialAxisPixelCount}, radius={preview.Candidate.Diagnostics.MeanLocalRadius:0.0}/{preview.Candidate.Diagnostics.MinLocalRadius:0.0}-{preview.Candidate.Diagnostics.MaxLocalRadius:0.0}, cycle={preview.Candidate.Diagnostics.DominantCycleScore:0.0}. " +
            $"points raw={preview.Candidate.Diagnostics.RawExtractedPointCount}, review={preview.ImportResult.Points.Count}.";
        _viewModel.StatusMessage = preview.ImportResult.Issues.Any(x => x.Severity == TrackLayoutIssueSeverity.Error)
            ? "Raster extraction has blocking issues."
            : preview.ImportResult.IsClosedLoop
                ? "Raster extraction candidate ready for review."
                : "Open scaffold accepted for further cleanup. Canonical save remains blocked until the loop is closed.";
        _viewModel.PreviewInstruction = BuildPreviewInstruction(_viewModel.PreviewMode);
        UpdateSelectionSummary();
        RenderPreview();
    }

    private void SmoothingSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSmoothingValueChanged)
            return;

        _viewModel.SmoothingStrength = e.NewValue;
        UpdateSmoothingPreview(e.NewValue);
    }

    private void ApplySmoothingButton_Click(object sender, RoutedEventArgs e)
    {
        if (_previewState is null || _smoothingBasePreviewState is null || _viewModel.SmoothingStrength <= 0d)
            return;

        var strength = _viewModel.SmoothingStrength;
        var selectedIndexes = GetSelectedPointIndices();
        var updated = _reviewState.ApplySmoothedPoints(
            BuildRequest(),
            _smoothingBasePreviewState,
            strength,
            _startFinishHint,
            NormalizeNullable(_viewModel.SourceName),
            NormalizeNullable(_viewModel.SourceAttribution),
            NormalizeNullable(_viewModel.Notes),
            ParseNullableDouble(_viewModel.LapLengthText));

        _smoothingBasePreviewState = null;
        SetPreviewState(updated, selectedIndexes);
        SetSmoothingStrength(0d);
        AppendCleanupNote($"Applied preview smoothing at strength {strength:0.00}.");
    }

    private void ResetSmoothingButton_Click(object sender, RoutedEventArgs e)
    {
        if (_smoothingBasePreviewState is null && _viewModel.SmoothingStrength <= 0d)
            return;

        ResetSmoothingPreview(restoreBasePreview: true, "Smoothing preview reset.");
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
                BrightnessScale = _viewModel.BrightnessScale,
                ForegroundPolarity = _viewModel.ForegroundPolarity,
                AlphaThreshold = _viewModel.AlphaThreshold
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

        DrawEditableHandles();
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

    private void DrawEditableHandles()
    {
        if (_previewState is null)
            return;

        var selected = new HashSet<int>(GetSelectedPointIndices());
        for (var index = 0; index < _previewState.ImportResult.Points.Count; index++)
        {
            var point = _previewState.ImportResult.Points[index];
            var marker = new Ellipse
            {
                Width = selected.Contains(index) ? 10d : 8d,
                Height = selected.Contains(index) ? 10d : 8d,
                Fill = selected.Contains(index) ? Brushes.Gold : Brushes.White,
                Stroke = Brushes.Black,
                StrokeThickness = 1d
            };
            Canvas.SetLeft(marker, point.X - (marker.Width / 2d));
            Canvas.SetTop(marker, point.Y - (marker.Height / 2d));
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

    private int? FindNearestPointIndex(Point click, BitmapSource bitmapSource, double radiusPixels)
    {
        if (_previewState is null || _previewState.ImportResult.Points.Count == 0)
            return null;

        var imagePoint = ToImagePoint(click, bitmapSource);
        var bestIndex = -1;
        var bestSquaredDistance = radiusPixels * radiusPixels;

        for (var index = 0; index < _previewState.ImportResult.Points.Count; index++)
        {
            var point = _previewState.ImportResult.Points[index];
            var dx = point.X - imagePoint.X;
            var dy = point.Y - imagePoint.Y;
            var squaredDistance = (dx * dx) + (dy * dy);
            if (squaredDistance > bestSquaredDistance)
                continue;

            bestSquaredDistance = squaredDistance;
            bestIndex = index;
        }

        return bestIndex >= 0 ? bestIndex : null;
    }

    private void AppendCleanupNote(string note)
    {
        _manualCleanupNotes.Add(note);
        _viewModel.StatusMessage = note;
    }

    private void UpdateSmoothingPreview(double strength)
    {
        if (_previewState is null)
            return;

        if (strength <= 0d)
        {
            if (_smoothingBasePreviewState is not null)
                ResetSmoothingPreview(restoreBasePreview: true, "Smoothing preview reset.");

            return;
        }

        var selectedIndexes = GetSelectedPointIndices();
        _smoothingBasePreviewState ??= _previewState;
        var smoothedPreview = _reviewState.PreviewSmoothPoints(_smoothingBasePreviewState, strength);
        SetPreviewState(smoothedPreview, selectedIndexes);
        _viewModel.StatusMessage = $"Smoothing preview active at strength {strength:0.00}. Apply or reset before accepting the import.";
    }

    private void ClearSmoothingPreviewIfActive()
    {
        if (_smoothingBasePreviewState is null || _viewModel.SmoothingStrength <= 0d)
            return;

        ResetSmoothingPreview(
            restoreBasePreview: true,
            "Smoothing preview cleared so manual point editing can continue on the base scaffold.");
    }

    private void ResetSmoothingPreview(bool restoreBasePreview, string? statusMessage = null)
    {
        var selectedIndexes = GetSelectedPointIndices();
        var basePreview = _smoothingBasePreviewState;
        _smoothingBasePreviewState = null;

        if (restoreBasePreview && basePreview is not null)
            SetPreviewState(basePreview, selectedIndexes);

        SetSmoothingStrength(0d);
        if (!string.IsNullOrWhiteSpace(statusMessage))
            _viewModel.StatusMessage = statusMessage;
    }

    private void SetSmoothingStrength(double value)
    {
        _suppressSmoothingValueChanged = true;
        _viewModel.SmoothingStrength = value;
        if (SmoothingSlider is not null)
            SmoothingSlider.Value = value;
        _suppressSmoothingValueChanged = false;
    }

    private string BuildImportNotes(string? existing) =>
        RasterImportNotesBuilder.Build(
            existing,
            _viewModel.ExtractionMode.ToString(),
            _previewState?.ProcessedImage.AppliedForegroundPolarity.ToString() ?? _viewModel.ForegroundPolarity.ToString(),
            _viewModel.RotationLabel,
            _viewModel.Threshold,
            _viewModel.BrightnessScale,
            _viewModel.InvertColors,
            _previewState?.ProcessedImage.AlphaMaskApplied ?? false,
            _manualCleanupNotes);

    private void InsertPointFromPreviewClick(Point click, BitmapSource bitmapSource)
    {
        if (_previewState is null)
            return;

        var imagePoint = ToImagePoint(click, bitmapSource);
        var segmentIndex = FindNearestSegmentStartIndex(imagePoint);
        if (segmentIndex is null)
            return;

        ApplyEditedPreview(
            preview => _reviewState.InsertPointAtSegment(
                BuildRequest(),
                preview,
                segmentIndex.Value,
                new TrackGeometryImportPoint
                {
                    Sequence = segmentIndex.Value + 2,
                    X = imagePoint.X,
                    Y = imagePoint.Y
                },
                _startFinishHint,
                NormalizeNullable(_viewModel.SourceName),
                NormalizeNullable(_viewModel.SourceAttribution),
                NormalizeNullable(_viewModel.Notes),
                ParseNullableDouble(_viewModel.LapLengthText)),
            [Math.Min(segmentIndex.Value + 1, Math.Max(0, _previewState.ImportResult.Points.Count - 1))]);

        AppendCleanupNote($"Inserted a cleanup point after segment {segmentIndex.Value + 1} in the raster preview.");
    }

    private void SelectPointFromPreview(Point click, BitmapSource bitmapSource)
    {
        var nearestIndex = FindNearestPointIndex(click, bitmapSource, PreviewPointSelectionRadius);
        if (nearestIndex is null)
            return;

        var selected = GetSelectedPointIndices();
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            if (selected.Contains(nearestIndex.Value))
                selected.Remove(nearestIndex.Value);
            else
                selected.Add(nearestIndex.Value);
        }
        else if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift && selected.Count > 0)
        {
            var anchor = selected[0];
            selected = Enumerable.Range(Math.Min(anchor, nearestIndex.Value), Math.Abs(anchor - nearestIndex.Value) + 1).ToList();
        }
        else
        {
            selected = [nearestIndex.Value];
        }

        SetSelectedPointIndexes(selected);
        EditablePointsList.ScrollIntoView(_viewModel.EditablePoints[nearestIndex.Value]);
        UpdateSelectionSummary();
        RenderPreview();
    }

    private void SetSelectedPointIndexes(IReadOnlyCollection<int> indexes)
    {
        _suppressSelectionChanged = true;
        EditablePointsList.SelectedItems.Clear();
        foreach (var index in indexes.OrderBy(x => x))
        {
            if (index >= 0 && index < _viewModel.EditablePoints.Count)
                EditablePointsList.SelectedItems.Add(_viewModel.EditablePoints[index]);
        }

        _suppressSelectionChanged = false;
        UpdateSelectionSummary();
    }

    private void ClearPreviewSelection()
    {
        _suppressSelectionChanged = true;
        EditablePointsList.SelectedItems.Clear();
        _suppressSelectionChanged = false;
    }

    private int? FindNearestSegmentStartIndex(Point imagePoint)
    {
        if (_previewState is null || _previewState.ImportResult.Points.Count < 2)
            return null;

        var points = _previewState.ImportResult.Points;
        var segmentCount = points.Count - 1;
        var bestIndex = -1;
        var bestSquaredDistance = double.MaxValue;

        for (var index = 0; index < segmentCount; index++)
        {
            var start = new Point(points[index].X, points[index].Y);
            var end = new Point(points[index + 1].X, points[index + 1].Y);
            var squaredDistance = DistanceToSegmentSquared(imagePoint, start, end);
            if (squaredDistance >= bestSquaredDistance)
                continue;

            bestSquaredDistance = squaredDistance;
            bestIndex = index;
        }

        return bestIndex >= 0 ? bestIndex : null;
    }

    private static double DistanceToSegmentSquared(Point point, Point start, Point end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var lengthSquared = (dx * dx) + (dy * dy);
        if (lengthSquared <= 0d)
        {
            var sx = point.X - start.X;
            var sy = point.Y - start.Y;
            return (sx * sx) + (sy * sy);
        }

        var t = ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / lengthSquared;
        t = Math.Clamp(t, 0d, 1d);
        var projectionX = start.X + (dx * t);
        var projectionY = start.Y + (dy * t);
        var px = point.X - projectionX;
        var py = point.Y - projectionY;
        return (px * px) + (py * py);
    }

    private Point ToImagePoint(Point previewPoint, BitmapSource bitmapSource)
    {
        var scaleX = bitmapSource.PixelWidth / Math.Max(1d, PreviewImage.ActualWidth);
        var scaleY = bitmapSource.PixelHeight / Math.Max(1d, PreviewImage.ActualHeight);
        return new Point(
            Math.Clamp(previewPoint.X * scaleX, 0d, bitmapSource.PixelWidth - 1d),
            Math.Clamp(previewPoint.Y * scaleY, 0d, bitmapSource.PixelHeight - 1d));
    }

    private static string BuildPreviewInstruction(PreviewInteractionMode mode) =>
        mode switch
        {
            PreviewInteractionMode.StartFinishHint => "Click preview to set start/finish.",
            PreviewInteractionMode.SelectCleanupPoint => "Click preview points to select cleanup handles. Shift/Ctrl extends selection.",
            PreviewInteractionMode.AddPoint => "Click the preview near a segment to insert a new scaffold point.",
            PreviewInteractionMode.DragPoint => "Drag an existing preview point to correct the scaffold.",
            _ => "Review the raster preview."
        };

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
