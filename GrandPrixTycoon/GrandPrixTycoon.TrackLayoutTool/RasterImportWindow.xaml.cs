using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Controls;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.TrackLayoutTool.Infrastructure;
using GrandPrixTycoon.TrackLayoutTool.Services;

namespace GrandPrixTycoon.TrackLayoutTool;

public partial class RasterImportWindow : Window
{
    private sealed class RasterImportViewModel : ObservableObject
    {
        private string _sourcePath = string.Empty;
        private TrackGeometryRasterExtractionMode _extractionMode;
        private TrackGeometryImportLoopDirection _preferredLoopDirection;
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

        public IReadOnlyList<TrackGeometryRasterExtractionMode> ExtractionModes { get; } =
            Enum.GetValues<TrackGeometryRasterExtractionMode>();

        public IReadOnlyList<TrackGeometryImportLoopDirection> LoopDirections { get; } =
            Enum.GetValues<TrackGeometryImportLoopDirection>();

        public ObservableCollection<TrackLayoutIssue> Issues { get; } = [];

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

        public string RotationLabel => $"{((RotationDegrees % 360d) + 360d) % 360d:0}°";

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
    }

    private readonly RasterImportReviewState _reviewState;
    private readonly RasterImportViewModel _viewModel;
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

    private void PreviewImage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_previewState is null || PreviewImage.Source is not BitmapSource bitmapSource)
            return;

        var click = e.GetPosition(PreviewImage);
        var scaleX = bitmapSource.PixelWidth / Math.Max(1d, PreviewImage.ActualWidth);
        var scaleY = bitmapSource.PixelHeight / Math.Max(1d, PreviewImage.ActualHeight);
        _startFinishHint = new TrackGeometryImportStartFinishHint
        {
            X = Math.Clamp(click.X * scaleX, 0d, bitmapSource.PixelWidth - 1d),
            Y = Math.Clamp(click.Y * scaleY, 0d, bitmapSource.PixelHeight - 1d)
        };

        RenderPreview();
    }

    private async void AcceptButton_Click(object sender, RoutedEventArgs e)
    {
        var preview = await RefreshPreviewAsync();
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
            var request = BuildRequest();
            var preview = _reviewState.Refresh(
                request,
                _startFinishHint,
                NormalizeNullable(_viewModel.SourceName),
                NormalizeNullable(_viewModel.SourceAttribution),
                NormalizeNullable(_viewModel.Notes),
                ParseNullableDouble(_viewModel.LapLengthText));

            _previewState = preview;
            ReplaceIssues(preview.ImportResult.Issues);
            _viewModel.PreviewSummary =
                $"Processed image: {preview.ProcessedImage.Width}x{preview.ProcessedImage.Height}px. " +
                $"Candidate points: {preview.Candidate.Points.Count}. Imported points after simplification: {preview.ImportResult.Points.Count}.";
            _viewModel.StatusMessage = preview.ImportResult.Issues.Any(x => x.Severity == TrackLayoutIssueSeverity.Error)
                ? "Raster extraction has blocking issues."
                : "Raster extraction candidate ready for review.";
            RenderPreview();
            return preview;
        }
        catch (Exception ex)
        {
            _previewState = null;
            ReplaceIssues([new TrackLayoutIssue(TrackLayoutIssueSeverity.Error, "Raster.Refresh.Failed", ex.Message)]);
            _viewModel.PreviewSummary = "Preview unavailable.";
            _viewModel.StatusMessage = $"Raster import failed: {ex.Message}";
            RenderPreview();
            return null;
        }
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
                Stroke = Brushes.DeepSkyBlue,
                StrokeThickness = 2d,
                Opacity = 0.9d
            };

            foreach (var point in _previewState.ImportResult.Points)
                polyline.Points.Add(new Point(point.X, point.Y));

            OverlayCanvas.Children.Add(polyline);
        }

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

    private void ReplaceIssues(IReadOnlyList<TrackLayoutIssue> issues)
    {
        _viewModel.Issues.Clear();
        foreach (var issue in issues.OrderByDescending(x => x.Severity))
            _viewModel.Issues.Add(issue);
    }

    private string BuildImportNotes(string? existing)
    {
        var extractionSummary =
            $"Raster import settings: mode={_viewModel.ExtractionMode}, rotation={_viewModel.RotationLabel}, threshold={_viewModel.Threshold:F2}, brightness={_viewModel.BrightnessScale:F2}, invert={_viewModel.InvertColors}.";
        return string.IsNullOrWhiteSpace(existing)
            ? extractionSummary
            : $"{existing.Trim()}{Environment.NewLine}{Environment.NewLine}{extractionSummary}";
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
