using System.IO;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.Infrastructure.Tracks;
using GrandPrixTycoon.TrackLayoutTool.Infrastructure;
using GrandPrixTycoon.TrackLayoutTool.Models;
using GrandPrixTycoon.TrackLayoutTool.Services;
using GrandPrixTycoon.TrackLayoutTool.ViewModels;
using Microsoft.Win32;

namespace GrandPrixTycoon.TrackLayoutTool;

public partial class MainWindow : Window
{
    private const double BaseCanvasSize = 880d;
    private const double CanvasMargin = 36d;
    private const double PointHandleRadius = 6d;

    private readonly ITrackGeometryImportService _geometryImportService;
    private readonly RasterImportReviewState _rasterImportReviewState;
    private readonly MainWindowViewModel _viewModel;
    private CancellationTokenSource? _refreshCts;
    private double _geometryZoom = 1d;
    private bool _isDraggingPoint;
    private TimelineBoundaryDrag? _timelineBoundaryDrag;

    public MainWindow()
    {
        InitializeComponent();

        var workspacePaths = RepoWorkspaceLocator.Resolve(Environment.GetCommandLineArgs());
        Directory.CreateDirectory(workspacePaths.LayoutDirectory);

        var trackCatalog = new SqliteTrackCatalog(workspacePaths.TrackDatabasePath);
        var serializer = new TrackLayoutSerializer();
        var validator = new TrackLayoutValidator(trackCatalog);
        var normalizer = new TrackLayoutNormalizer();
        var projectionService = new TrackLayoutProjectionService();
        var demandBuilder = new TrackLayoutDemandProfileBuilder();
        var workspaceService = new TrackLayoutWorkspaceService(serializer);
        var uiDispatcher = new SynchronizationContextUiDispatcher();
        var importSerializer = new TrackGeometryImportSerializer();
        var importValidator = new TrackGeometryImportValidator();
        _geometryImportService = new TrackGeometryImportService(importSerializer, importValidator);
        var rasterValidator = new TrackGeometryRasterExtractionValidator();
        var pointSimplifier = new TrackGeometryImportPointSimplifier();
        var cleanupService = new RasterImportCleanupService();
        _rasterImportReviewState = new RasterImportReviewState(
            new RasterImageProcessingService(),
            new RasterCenterlineExtractionService(),
            rasterValidator,
            pointSimplifier,
            cleanupService,
            new RasterImportSmoothingService());

        _viewModel = new MainWindowViewModel(
            uiDispatcher,
            workspacePaths,
            trackCatalog,
            serializer,
            validator,
            normalizer,
            projectionService,
            demandBuilder,
            workspaceService);

        _viewModel.StateChanged += ViewModel_StateChanged;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        DataContext = _viewModel;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.InitializeAsync();
            await RefreshAndRenderAsync();
        }
        catch (Exception ex)
        {
            _viewModel.SetStatus($"Startup failed: {ex.Message}");
        }
    }

    private async void NewLayoutButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.CreateNewLayout();
        await RefreshAndRenderAsync();
    }

    private async void DuplicateButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.PreviewDocument is null)
            return;

        var prompt = new VariantPromptWindow(
            $"{_viewModel.VariantSlug}-copy",
            $"{_viewModel.VariantName} Copy")
        {
            Owner = this
        };

        if (prompt.ShowDialog() != true)
            return;

        _viewModel.DuplicateCurrentLayout(prompt.VariantSlug, prompt.VariantName);
        await RefreshAndRenderAsync();
    }

    private async void OpenButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Track layout (*.json)|*.json",
            InitialDirectory = _viewModel.LayoutDirectory,
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            await _viewModel.OpenAsync(dialog.FileName);
            await RefreshAndRenderAsync();
        }
        catch (Exception ex)
        {
            _viewModel.SetStatus($"Open failed: {ex.Message}");
        }
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.SaveAsync();
            await RefreshAndRenderAsync();
        }
        catch (Exception ex)
        {
            _viewModel.SetStatus($"Save failed: {ex.Message}");
        }
    }

    private async void SaveAsButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "Track layout (*.json)|*.json",
            InitialDirectory = _viewModel.LayoutDirectory,
            FileName = $"{_viewModel.SelectedTrack?.Id}-{_viewModel.VariantSlug}.json",
            AddExtension = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            await _viewModel.SaveAsync(dialog.FileName);
            await RefreshAndRenderAsync();
        }
        catch (Exception ex)
        {
            _viewModel.SetStatus($"Save As failed: {ex.Message}");
        }
    }

    private async void ImportGeometryButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Supported geometry imports (*.json;*.csv;*.png;*.jpg;*.jpeg;*.bmp)|*.json;*.csv;*.png;*.jpg;*.jpeg;*.bmp|Geometry scaffold JSON (*.json)|*.json|CSV point list (*.csv)|*.csv|Raster maps (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var importResult = await ReviewAndImportGeometryAsync(dialog.FileName);
            if (importResult is null)
                return;

            _viewModel.ImportGeometry(importResult);
            await RefreshAndRenderAsync();
        }
        catch (Exception ex)
        {
            _viewModel.SetStatus($"Geometry import failed: {ex.Message}");
        }
    }

    private async void NormalizeButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.NormalizeGeometry();
        await RefreshAndRenderAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) =>
        await RefreshAndRenderAsync();

    private async void AddCenterPointButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AddPoint(0.5d, 0.5d);
        await RefreshAndRenderAsync();
    }

    private async void DeletePointButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.DeleteSelectedPoint();
        await RefreshAndRenderAsync();
    }

    private async void AddMinisectorButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AddMinisector();
        await RefreshAndRenderAsync();
    }

    private async void SplitMinisectorButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.SplitSelectedMinisector();
        await RefreshAndRenderAsync();
    }

    private async void MergeMinisectorButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.MergeSelectedMinisectorWithNext();
        await RefreshAndRenderAsync();
    }

    private async void DeleteMinisectorButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.DeleteSelectedMinisector();
        await RefreshAndRenderAsync();
    }

    private async void EditorGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e) =>
        await RefreshAndRenderAsync();

    private void GeometryScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        _geometryZoom = e.Delta > 0 ? Math.Min(3d, _geometryZoom + 0.1d) : Math.Max(0.6d, _geometryZoom - 0.1d);
        GeometryCanvas.Width = BaseCanvasSize * _geometryZoom;
        GeometryCanvas.Height = BaseCanvasSize * _geometryZoom;
        RenderGeometryCanvas();
        e.Handled = true;
    }

    private void GeometryCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var point = e.GetPosition(GeometryCanvas);

        if (e.ClickCount >= 2)
        {
            var normalized = ToNormalizedPoint(point);
            _viewModel.AddPoint(normalized.X, normalized.Y);
            _ = RefreshAndRenderAsync();
            return;
        }

        var selected = FindPointAtCanvasPosition(point);
        if (selected is not null)
        {
            _viewModel.SelectedPoint = selected;
            _isDraggingPoint = true;
            GeometryCanvas.CaptureMouse();
            RenderGeometryCanvas();
        }
    }

    private void GeometryCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDraggingPoint || _viewModel.SelectedPoint is null)
            return;

        var normalized = ToNormalizedPoint(e.GetPosition(GeometryCanvas));
        _viewModel.SelectedPoint.X = normalized.X;
        _viewModel.SelectedPoint.Y = normalized.Y;
        RenderGeometryCanvas();
    }

    private async void GeometryCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDraggingPoint)
            return;

        _isDraggingPoint = false;
        GeometryCanvas.ReleaseMouseCapture();
        await RefreshAndRenderAsync();
    }

    private void TimelineCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var point = e.GetPosition(TimelineCanvas);
        _timelineBoundaryDrag = TryStartTimelineBoundaryDrag(point);
        if (_timelineBoundaryDrag is not null)
        {
            TimelineCanvas.CaptureMouse();
            return;
        }

        var minisector = FindMinisectorAtTimelinePosition(point.X);
        if (minisector is not null)
        {
            _viewModel.SelectedMinisector = minisector;
            RenderTimelineCanvas();
            RenderGeometryCanvas();
        }
    }

    private void TimelineCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (_timelineBoundaryDrag is null || e.LeftButton != MouseButtonState.Pressed)
            return;

        var lapLength = Math.Max(_viewModel.LapLengthMeters, 1d);
        var point = e.GetPosition(TimelineCanvas);
        var proposed = ToTimelineDistance(point.X, lapLength);
        ApplyTimelineBoundaryDrag(_timelineBoundaryDrag, proposed);
        RenderTimelineCanvas();
        RenderGeometryCanvas();
    }

    private async void TimelineCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_timelineBoundaryDrag is null)
            return;

        _timelineBoundaryDrag = null;
        TimelineCanvas.ReleaseMouseCapture();
        await RefreshAndRenderAsync();
    }

    private async void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete)
            return;

        if (GeometryCanvas.IsMouseOver || PointsDataGridHasFocus())
        {
            _viewModel.DeleteSelectedPoint();
            await RefreshAndRenderAsync();
            return;
        }

        _viewModel.DeleteSelectedMinisector();
        await RefreshAndRenderAsync();
    }

    private void ViewModel_StateChanged(object? sender, EventArgs e) => ScheduleRefresh();

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.SelectedPoint) or nameof(MainWindowViewModel.SelectedMinisector))
        {
            RenderGeometryCanvas();
            RenderTimelineCanvas();
        }
    }

    private void ScheduleRefresh()
    {
        _refreshCts?.Cancel();
        _refreshCts = new CancellationTokenSource();
        var token = _refreshCts.Token;

        _ = Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                await Task.Delay(150, token);
                if (!token.IsCancellationRequested)
                    await RefreshAndRenderAsync(token);
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    private async Task RefreshAndRenderAsync(CancellationToken ct = default)
    {
        try
        {
            _ = await _viewModel.RefreshPreviewAsync(ct);
            RenderGeometryCanvas();
            RenderTimelineCanvas();
        }
        catch (Exception ex)
        {
            _viewModel.SetStatus($"Refresh failed: {ex.Message}");
        }
    }

    private async Task<TrackGeometryImportResult?> ReviewAndImportGeometryAsync(string path)
    {
        var extension = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (extension is ".png" or ".jpg" or ".jpeg" or ".bmp")
        {
            var rasterWindow = new RasterImportWindow(path, _rasterImportReviewState)
            {
                Owner = this
            };

            return rasterWindow.ShowDialog() == true
                ? rasterWindow.AcceptedImportResult
                : null;
        }

        if (extension == ".csv")
        {
            var csvPrompt = ImportGeometryWindow.CreateForCsv(path);
            csvPrompt.Owner = this;

            if (csvPrompt.ShowDialog() != true)
                return null;

            var csvImport = await _geometryImportService.ImportAsync(path, csvPrompt.SelectedCoordinateSpace);
            var reviewedCsvImport = csvPrompt.ApplyOverrides(csvImport);
            return ConfirmImportWarnings(reviewedCsvImport) ? reviewedCsvImport : null;
        }

        var importResult = await _geometryImportService.ImportAsync(path);
        var reviewPrompt = ImportGeometryWindow.CreateForResult(path, importResult);
        reviewPrompt.Owner = this;

        if (reviewPrompt.ShowDialog() != true)
            return null;

        var reviewedImport = reviewPrompt.ApplyOverrides(importResult);
        return ConfirmImportWarnings(reviewedImport) ? reviewedImport : null;
    }

    private bool ConfirmImportWarnings(TrackGeometryImportResult importResult)
    {
        var warnings = importResult.Issues
            .Where(x => x.Severity == TrackLayoutIssueSeverity.Warning)
            .Select(x => $"- {x.Message}")
            .ToList();

        if (warnings.Count == 0)
            return true;

        var message = string.Join(Environment.NewLine, warnings);
        var result = MessageBox.Show(
            this,
            $"Import warnings:{Environment.NewLine}{Environment.NewLine}{message}{Environment.NewLine}{Environment.NewLine}Continue with this scaffold?",
            Title,
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        return result == MessageBoxResult.Yes;
    }

    private void RenderGeometryCanvas()
    {
        GeometryCanvas.Children.Clear();
        var document = _viewModel.PreviewDocument;
        if (document is null)
            return;

        DrawCanvasBackgroundGrid();
        DrawGeometryPolyline(document);
        DrawSelectedMinisectorOverlay(document);
        DrawProjectionSamples(document);
        DrawStartFinishMarker(document);
        DrawGeometryPoints(document);
    }

    private void RenderTimelineCanvas()
    {
        TimelineCanvas.Children.Clear();
        TimelineCanvas.Height = 120d;

        var lapLength = Math.Max(_viewModel.LapLengthMeters, 1d);
        var width = Math.Max(TimelineCanvas.ActualWidth, 400d);
        var usableWidth = width - (CanvasMargin * 2d);
        var barTop = 38d;
        var barHeight = 46d;

        var axis = new Line
        {
            X1 = CanvasMargin,
            X2 = width - CanvasMargin,
            Y1 = barTop + (barHeight / 2d),
            Y2 = barTop + (barHeight / 2d),
            Stroke = Brushes.DimGray,
            StrokeThickness = 1d
        };
        TimelineCanvas.Children.Add(axis);

        foreach (var minisector in _viewModel.Minisectors)
        {
            var x1 = CanvasMargin + (minisector.StartDistanceMeters / lapLength * usableWidth);
            var x2 = CanvasMargin + (minisector.EndDistanceMeters / lapLength * usableWidth);
            var rect = new Rectangle
            {
                Width = Math.Max(2d, x2 - x1),
                Height = barHeight,
                Fill = CreatePhaseBrush(minisector.Phase),
                Stroke = minisector == _viewModel.SelectedMinisector ? Brushes.White : Brushes.Transparent,
                StrokeThickness = minisector == _viewModel.SelectedMinisector ? 2d : 0d
            };
            Canvas.SetLeft(rect, x1);
            Canvas.SetTop(rect, barTop);
            TimelineCanvas.Children.Add(rect);

            var label = new TextBlock
            {
                Text = minisector.Label,
                Foreground = Brushes.White,
                FontSize = 11d
            };
            Canvas.SetLeft(label, x1 + 4d);
            Canvas.SetTop(label, barTop + 14d);
            TimelineCanvas.Children.Add(label);

            var boundaryLine = new Line
            {
                X1 = x1,
                X2 = x1,
                Y1 = barTop - 10d,
                Y2 = barTop + barHeight + 10d,
                Stroke = Brushes.Black,
                StrokeThickness = 1d
            };
            TimelineCanvas.Children.Add(boundaryLine);
        }

        var endLabel = new TextBlock
        {
            Text = $"{lapLength:F0}m",
            Foreground = Brushes.LightGray
        };
        Canvas.SetLeft(endLabel, width - CanvasMargin - 40d);
        Canvas.SetTop(endLabel, 8d);
        TimelineCanvas.Children.Add(endLabel);

        var zeroLabel = new TextBlock
        {
            Text = "0m",
            Foreground = Brushes.LightGray
        };
        Canvas.SetLeft(zeroLabel, CanvasMargin);
        Canvas.SetTop(zeroLabel, 8d);
        TimelineCanvas.Children.Add(zeroLabel);
    }

    private void DrawCanvasBackgroundGrid()
    {
        var width = Math.Max(GeometryCanvas.Width, 100d);
        var height = Math.Max(GeometryCanvas.Height, 100d);
        for (var i = 1; i < 10; i++)
        {
            var x = width / 10d * i;
            var y = height / 10d * i;
            GeometryCanvas.Children.Add(new Line { X1 = x, X2 = x, Y1 = 0, Y2 = height, Stroke = new SolidColorBrush(Color.FromRgb(24, 32, 40)), StrokeThickness = 1 });
            GeometryCanvas.Children.Add(new Line { X1 = 0, X2 = width, Y1 = y, Y2 = y, Stroke = new SolidColorBrush(Color.FromRgb(24, 32, 40)), StrokeThickness = 1 });
        }
    }

    private void DrawGeometryPolyline(TrackLayoutDocument document)
    {
        var polyline = new Polyline
        {
            Stroke = Brushes.LightGray,
            StrokeThickness = 3d
        };

        foreach (var point in document.Geometry.Points.OrderBy(x => x.Sequence))
            polyline.Points.Add(ToCanvasPoint(point.X, point.Y));

        GeometryCanvas.Children.Add(polyline);
    }

    private void DrawSelectedMinisectorOverlay(TrackLayoutDocument document)
    {
        if (_viewModel.SelectedMinisector is null)
            return;

        var selected = _viewModel.SelectedMinisector;
        var sampleCount = 36;
        var polyline = new Polyline
        {
            Stroke = Brushes.Orange,
            StrokeThickness = 6d,
            Opacity = 0.75d
        };

        for (var i = 0; i <= sampleCount; i++)
        {
            var t = i / (double)sampleCount;
            var lapDistance = selected.StartDistanceMeters + ((selected.EndDistanceMeters - selected.StartDistanceMeters) * t);
            var projection = _viewModel.ProjectionSamples.Count > 0
                ? _viewModel.PreviewDocument is not null
                    ? new TrackLayoutProjectionService().Project(document, lapDistance)
                    : null
                : null;
            if (projection is null)
                continue;

            polyline.Points.Add(ToCanvasPoint(projection.X, projection.Y));
        }

        GeometryCanvas.Children.Add(polyline);
    }

    private void DrawProjectionSamples(TrackLayoutDocument document)
    {
        var labels = new[] { "0%", "25%", "50%", "75%", "100%" };
        for (var i = 0; i < _viewModel.ProjectionSamples.Count; i++)
        {
            var sample = _viewModel.ProjectionSamples[i];
            var point = ToCanvasPoint(sample.X, sample.Y);
            var ellipse = new Ellipse
            {
                Width = 10d,
                Height = 10d,
                Fill = Brushes.DeepSkyBlue,
                Stroke = Brushes.White,
                StrokeThickness = 1d
            };
            Canvas.SetLeft(ellipse, point.X - 5d);
            Canvas.SetTop(ellipse, point.Y - 5d);
            GeometryCanvas.Children.Add(ellipse);

            var label = new TextBlock
            {
                Text = labels[Math.Min(i, labels.Length - 1)],
                Foreground = Brushes.White,
                FontSize = 11d
            };
            Canvas.SetLeft(label, point.X + 8d);
            Canvas.SetTop(label, point.Y - 6d);
            GeometryCanvas.Children.Add(label);
        }
    }

    private void DrawStartFinishMarker(TrackLayoutDocument document)
    {
        var startFinish = new TrackLayoutProjectionService().Project(document, 0d);
        var point = ToCanvasPoint(startFinish.X, startFinish.Y);

        var square = new Rectangle
        {
            Width = 14d,
            Height = 14d,
            Fill = Brushes.LimeGreen,
            Stroke = Brushes.Black,
            StrokeThickness = 1d
        };
        Canvas.SetLeft(square, point.X - 7d);
        Canvas.SetTop(square, point.Y - 7d);
        GeometryCanvas.Children.Add(square);

        var label = new TextBlock
        {
            Text = "SF",
            Foreground = Brushes.White,
            FontWeight = FontWeights.Bold
        };
        Canvas.SetLeft(label, point.X + 10d);
        Canvas.SetTop(label, point.Y - 10d);
        GeometryCanvas.Children.Add(label);
    }

    private void DrawGeometryPoints(TrackLayoutDocument document)
    {
        foreach (var point in _viewModel.Points)
        {
            var canvasPoint = ToCanvasPoint(point.X, point.Y);
            var ellipse = new Ellipse
            {
                Width = point == _viewModel.SelectedPoint ? 16d : 12d,
                Height = point == _viewModel.SelectedPoint ? 16d : 12d,
                Fill = point == _viewModel.SelectedPoint ? Brushes.OrangeRed : Brushes.White,
                Stroke = Brushes.Black,
                StrokeThickness = 1d
            };
            Canvas.SetLeft(ellipse, canvasPoint.X - (ellipse.Width / 2d));
            Canvas.SetTop(ellipse, canvasPoint.Y - (ellipse.Height / 2d));
            GeometryCanvas.Children.Add(ellipse);

            var label = new TextBlock
            {
                Text = point.Sequence.ToString(),
                Foreground = Brushes.White,
                FontSize = 10d
            };
            Canvas.SetLeft(label, canvasPoint.X + 8d);
            Canvas.SetTop(label, canvasPoint.Y - 8d);
            GeometryCanvas.Children.Add(label);
        }
    }

    private GeometryPointEditorItem? FindPointAtCanvasPosition(Point point)
    {
        foreach (var item in _viewModel.Points)
        {
            var canvasPoint = ToCanvasPoint(item.X, item.Y);
            if ((canvasPoint - point).Length <= PointHandleRadius * 2d)
                return item;
        }

        return null;
    }

    private MinisectorEditorItem? FindMinisectorAtTimelinePosition(double x)
    {
        var lapLength = Math.Max(_viewModel.LapLengthMeters, 1d);
        var distance = ToTimelineDistance(x, lapLength);
        return _viewModel.Minisectors.FirstOrDefault(m =>
            distance >= m.StartDistanceMeters && distance <= m.EndDistanceMeters);
    }

    private TimelineBoundaryDrag? TryStartTimelineBoundaryDrag(Point point)
    {
        var lapLength = Math.Max(_viewModel.LapLengthMeters, 1d);
        var width = Math.Max(TimelineCanvas.ActualWidth, 400d);
        var usableWidth = width - (CanvasMargin * 2d);
        const double threshold = 6d;

        for (var i = 0; i < _viewModel.Minisectors.Count; i++)
        {
            var minisector = _viewModel.Minisectors[i];
            if (i > 0)
            {
                var startX = CanvasMargin + (minisector.StartDistanceMeters / lapLength * usableWidth);
                if (Math.Abs(point.X - startX) <= threshold)
                    return new TimelineBoundaryDrag(i, true);
            }

            if (i < _viewModel.Minisectors.Count - 1)
            {
                var endX = CanvasMargin + (minisector.EndDistanceMeters / lapLength * usableWidth);
                if (Math.Abs(point.X - endX) <= threshold)
                    return new TimelineBoundaryDrag(i, false);
            }
        }

        return null;
    }

    private void ApplyTimelineBoundaryDrag(TimelineBoundaryDrag drag, double proposedDistance)
    {
        var current = _viewModel.Minisectors[drag.Index];
        if (drag.IsStartBoundary && drag.Index > 0)
        {
            var previous = _viewModel.Minisectors[drag.Index - 1];
            var newStart = Math.Clamp(proposedDistance, previous.StartDistanceMeters + 1d, current.EndDistanceMeters - 1d);
            previous.EndDistanceMeters = newStart;
            current.StartDistanceMeters = newStart;
        }
        else if (!drag.IsStartBoundary && drag.Index < _viewModel.Minisectors.Count - 1)
        {
            var next = _viewModel.Minisectors[drag.Index + 1];
            var newEnd = Math.Clamp(proposedDistance, current.StartDistanceMeters + 1d, next.EndDistanceMeters - 1d);
            current.EndDistanceMeters = newEnd;
            next.StartDistanceMeters = newEnd;
        }
    }

    private Point ToCanvasPoint(double x, double y)
    {
        var width = Math.Max(GeometryCanvas.Width, 100d);
        var height = Math.Max(GeometryCanvas.Height, 100d);
        var usableWidth = width - (CanvasMargin * 2d);
        var usableHeight = height - (CanvasMargin * 2d);
        return new Point(
            CanvasMargin + (Math.Clamp(x, 0d, 1d) * usableWidth),
            CanvasMargin + ((1d - Math.Clamp(y, 0d, 1d)) * usableHeight));
    }

    private Point ToNormalizedPoint(Point canvasPoint)
    {
        var width = Math.Max(GeometryCanvas.Width, 100d);
        var height = Math.Max(GeometryCanvas.Height, 100d);
        var usableWidth = width - (CanvasMargin * 2d);
        var usableHeight = height - (CanvasMargin * 2d);
        var x = (canvasPoint.X - CanvasMargin) / usableWidth;
        var y = 1d - ((canvasPoint.Y - CanvasMargin) / usableHeight);
        return new Point(Math.Clamp(x, 0d, 1d), Math.Clamp(y, 0d, 1d));
    }

    private double ToTimelineDistance(double x, double lapLength)
    {
        var width = Math.Max(TimelineCanvas.ActualWidth, 400d);
        var usableWidth = width - (CanvasMargin * 2d);
        var normalized = Math.Clamp((x - CanvasMargin) / usableWidth, 0d, 1d);
        return normalized * lapLength;
    }

    private static Brush CreatePhaseBrush(GrandPrixTycoon.Application.Game.RaceWeekend.MinisectorPhase phase) =>
        phase switch
        {
            GrandPrixTycoon.Application.Game.RaceWeekend.MinisectorPhase.Entry => new SolidColorBrush(Color.FromRgb(197, 90, 17)),
            GrandPrixTycoon.Application.Game.RaceWeekend.MinisectorPhase.Apex => new SolidColorBrush(Color.FromRgb(35, 123, 212)),
            GrandPrixTycoon.Application.Game.RaceWeekend.MinisectorPhase.Exit => new SolidColorBrush(Color.FromRgb(18, 160, 95)),
            _ => new SolidColorBrush(Color.FromRgb(112, 123, 141))
        };

    private bool PointsDataGridHasFocus() =>
        FocusManager.GetFocusedElement(this) is DependencyObject focused &&
        FindAncestor<DataGrid>(focused) is not null;

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match)
                return match;

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private sealed record TimelineBoundaryDrag(int Index, bool IsStartBoundary);
}
