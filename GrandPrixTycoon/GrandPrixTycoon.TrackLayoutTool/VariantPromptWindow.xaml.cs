using System.Windows;
using GrandPrixTycoon.TrackLayoutTool.Infrastructure;

namespace GrandPrixTycoon.TrackLayoutTool;

public partial class VariantPromptWindow : Window
{
    private sealed class VariantPromptViewModel : ObservableObject
    {
        private string _variantSlug;
        private string _variantName;

        public VariantPromptViewModel(string variantSlug, string variantName)
        {
            _variantSlug = variantSlug;
            _variantName = variantName;
        }

        public string VariantSlug
        {
            get => _variantSlug;
            set => SetProperty(ref _variantSlug, value);
        }

        public string VariantName
        {
            get => _variantName;
            set => SetProperty(ref _variantName, value);
        }
    }

    private readonly VariantPromptViewModel _viewModel;

    public VariantPromptWindow(string variantSlug, string variantName)
    {
        InitializeComponent();
        _viewModel = new VariantPromptViewModel(variantSlug, variantName);
        DataContext = _viewModel;
    }

    public string VariantSlug => _viewModel.VariantSlug.Trim();
    public string VariantName => _viewModel.VariantName.Trim();

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(VariantSlug))
        {
            MessageBox.Show(this, "Variant slug is required.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
        Close();
    }
}
