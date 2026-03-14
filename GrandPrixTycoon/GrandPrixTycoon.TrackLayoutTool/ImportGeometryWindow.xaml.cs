using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.TrackLayoutTool.Infrastructure;

namespace GrandPrixTycoon.TrackLayoutTool;

public partial class ImportGeometryWindow : Window
{
    private sealed class ImportGeometryViewModel : ObservableObject
    {
        private TrackGeometryImportCoordinateSpace _selectedCoordinateSpace;
        private string? _sourceName;
        private string? _sourceAttribution;
        private string? _lapLengthText;
        private string? _notes;

        public string SourcePath { get; init; } = string.Empty;
        public string SourceType { get; init; } = string.Empty;
        public bool AllowCoordinateSpaceEdit { get; init; }
        public string PointCountText { get; init; } = "Imported point count will be available after import.";
        public ObservableCollection<TrackLayoutIssue> Issues { get; } = [];
        public IReadOnlyList<TrackGeometryImportCoordinateSpace> CoordinateSpaces { get; } =
            Enum.GetValues<TrackGeometryImportCoordinateSpace>();

        public TrackGeometryImportCoordinateSpace SelectedCoordinateSpace
        {
            get => _selectedCoordinateSpace;
            set => SetProperty(ref _selectedCoordinateSpace, value);
        }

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
    }

    private readonly ImportGeometryViewModel _viewModel;

    private ImportGeometryWindow(ImportGeometryViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
    }

    public TrackGeometryImportCoordinateSpace SelectedCoordinateSpace => _viewModel.SelectedCoordinateSpace;

    public static ImportGeometryWindow CreateForCsv(string path)
    {
        var fileName = Path.GetFileNameWithoutExtension(path);
        return new ImportGeometryWindow(new ImportGeometryViewModel
        {
            SourcePath = path,
            SourceType = TrackGeometryImportSourceType.PointList.ToString(),
            AllowCoordinateSpaceEdit = true,
            SelectedCoordinateSpace = TrackGeometryImportCoordinateSpace.Normalized2D,
            SourceName = fileName,
            Notes = "Imported from CSV point list."
        });
    }

    public static ImportGeometryWindow CreateForResult(string path, TrackGeometryImportResult importResult)
    {
        var viewModel = new ImportGeometryViewModel
        {
            SourcePath = path,
            SourceType = importResult.SourceType.ToString(),
            AllowCoordinateSpaceEdit = false,
            SelectedCoordinateSpace = importResult.CoordinateSpace,
            PointCountText = importResult.Points.Count.ToString(CultureInfo.InvariantCulture),
            SourceName = importResult.SourceName,
            SourceAttribution = importResult.SourceAttribution,
            LapLengthText = importResult.LapLengthMeters?.ToString("F2", CultureInfo.InvariantCulture),
            Notes = importResult.Notes
        };

        foreach (var issue in importResult.Issues)
            viewModel.Issues.Add(issue);

        return new ImportGeometryWindow(viewModel);
    }

    public TrackGeometryImportResult ApplyOverrides(TrackGeometryImportResult importResult)
    {
        ArgumentNullException.ThrowIfNull(importResult);

        var lapLength = string.IsNullOrWhiteSpace(_viewModel.LapLengthText)
            ? importResult.LapLengthMeters
            : double.Parse(_viewModel.LapLengthText, NumberStyles.Float, CultureInfo.InvariantCulture);

        return importResult with
        {
            CoordinateSpace = _viewModel.SelectedCoordinateSpace,
            SourceName = string.IsNullOrWhiteSpace(_viewModel.SourceName) ? null : _viewModel.SourceName.Trim(),
            SourceAttribution = string.IsNullOrWhiteSpace(_viewModel.SourceAttribution) ? null : _viewModel.SourceAttribution.Trim(),
            LapLengthMeters = lapLength,
            Notes = string.IsNullOrWhiteSpace(_viewModel.Notes) ? null : _viewModel.Notes.Trim()
        };
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        double lapLength = 0d;
        if (!string.IsNullOrWhiteSpace(_viewModel.LapLengthText) &&
            !double.TryParse(_viewModel.LapLengthText, NumberStyles.Float, CultureInfo.InvariantCulture, out lapLength))
        {
            MessageBox.Show(this, "Lap length hint must be a valid number.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!string.IsNullOrWhiteSpace(_viewModel.LapLengthText) && lapLength <= 0d)
        {
            MessageBox.Show(this, "Lap length hint must be positive when provided.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
        Close();
    }
}
