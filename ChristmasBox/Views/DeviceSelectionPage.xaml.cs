using ChristmasBox.ViewModels;

namespace ChristmasBox.Views;

public partial class DeviceSelectionPage : ContentPage
{
    private readonly DeviceSelectionViewModel _viewModel;
    private bool _closing;

    public DeviceSelectionPage(DeviceSelectionViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.Connected += OnConnected;
        Window.Stopped += OnWindowStopped;
        _viewModel.ScanCommand.Execute(null);
    }

    protected override void OnDisappearing()
    {
        _viewModel.CancelOperations();
        _viewModel.Connected -= OnConnected;
        Window.Stopped -= OnWindowStopped;
        base.OnDisappearing();
    }

    private async void OnConnected(object? sender, EventArgs e) => await CloseAsync();
    private async void OnCancelClicked(object? sender, EventArgs e) => await CloseAsync();
    private void OnWindowStopped(object? sender, EventArgs e) => _viewModel.CancelOperations();
    private void OnOpenSettingsClicked(object? sender, EventArgs e) => AppInfo.Current.ShowSettingsUI();

    private async Task CloseAsync()
    {
        if (_closing)
        {
            return;
        }
        _closing = true;
        _viewModel.CancelOperations();
        await Navigation.PopModalAsync();
    }
}
