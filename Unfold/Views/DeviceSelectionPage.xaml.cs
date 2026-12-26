using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using Microsoft.Extensions.Logging;

namespace ChristmasBox.Views;

public enum DeviceSelectionResult
{
    Cancelled,
    Connected,
    CancelPreparation
}

public partial class DeviceSelectionPage : ContentPage
{
    private readonly DeviceSelectionViewModel _viewModel;
    private readonly IBluetoothService _bluetoothService;
    private readonly ILogger<DeviceSelectionPage> _logger;
    private readonly TaskCompletionSource<DeviceSelectionResult> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _closing;
    private bool? _isCompactWizard;
    private bool _isActive;

    public DeviceSelectionPage(DeviceSelectionViewModel viewModel, IBluetoothService bluetoothService,
        ILogger<DeviceSelectionPage> logger)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _bluetoothService = bluetoothService;
        _logger = logger;
    }

    public Task<DeviceSelectionResult> Completion => _completion.Task;

    public void ShowPreparationProgress()
    {
        PreparationProgress.IsVisible = true;
        PreparationSegments.IsVisible = true;
        _viewModel.IsPreparing = true;
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var isCompact = width > height;
        if (_isCompactWizard == isCompact)
        {
            return;
        }
        _isCompactWizard = isCompact;
        WizardLayout.Padding = isCompact ? new Thickness(14, 8, 14, 8) : new Thickness(22, 20, 22, 18);
        WizardLayout.RowSpacing = isCompact ? 6 : 14;
        WizardHeader.Spacing = isCompact ? 2 : 5;
        WizardBrand.FontSize = isCompact ? 20 : 28;
        WizardTagline.IsVisible = !isCompact;
        WizardStepTitle.FontSize = isCompact ? 20 : 25;
        WizardStepDescription.IsVisible = !isCompact;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _isActive = true;
        _viewModel.Connected += OnConnected;
        _bluetoothService.ConnectionStateChanged += OnConnectionStateChanged;
        Window.Stopped += OnWindowStopped;
        _viewModel.RefreshConnection();
        if (_viewModel.ShowSelectionControls)
        {
            _viewModel.ScanCommand.Execute(null);
        }
    }

    protected override void OnDisappearing()
    {
        _isActive = false;
        _viewModel.CancelOperations();
        _viewModel.Connected -= OnConnected;
        _bluetoothService.ConnectionStateChanged -= OnConnectionStateChanged;
        Window.Stopped -= OnWindowStopped;
        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed()
    {
        if (_viewModel.IsDisconnecting)
        {
            return true;
        }
        if (_viewModel.IsPreparing && _viewModel.IsConnected && _viewModel.IsChangingDevice)
        {
            _viewModel.CancelDeviceChange();
        }
        else
        {
            CloseFromBack();
        }
        return true;
    }

    private async void CloseFromBack() => await CloseAsync(DeviceSelectionResult.Cancelled);
    private async void OnConnected(object? sender, EventArgs e)
    {
        _viewModel.RefreshConnection();
#if ANDROID
        var sound = PlayConnectionSuccessSoundAsync();
#endif
        if (!_viewModel.IsPreparing)
        {
            await CloseAsync(DeviceSelectionResult.Connected);
        }
#if ANDROID
        await sound;
#endif
    }

#if ANDROID
    private async Task PlayConnectionSuccessSoundAsync()
    {
        try
        {
            await SuccessSound.PlayAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Het verbindingssignaal afspelen mislukt.");
        }
    }
#endif

    private void OnConnectionStateChanged(object? sender, bool connected) =>
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_isActive)
            {
                _viewModel.RefreshConnection();
            }
        });

    private async void OnShowSummaryClicked(object? sender, EventArgs e)
    {
        _viewModel.RefreshConnection();
        if (_viewModel.CanContinue)
        {
            await CloseAsync(DeviceSelectionResult.Connected);
        }
        else
        {
            _viewModel.StatusText = "Verbind eerst je Unfold Box.";
        }
    }

    private void OnChangeDeviceClicked(object? sender, EventArgs e)
    {
        _viewModel.BeginDeviceChange();
        if (_viewModel.ScanCommand.CanExecute(null))
        {
            _viewModel.ScanCommand.Execute(null);
        }
    }

    private async void OnCancelClicked(object? sender, EventArgs e)
    {
        if (_viewModel.IsPreparing && _viewModel.IsConnected && _viewModel.IsChangingDevice)
        {
            _viewModel.CancelDeviceChange();
        }
        else
        {
            await CloseAsync(DeviceSelectionResult.Cancelled);
        }
    }

    private async void OnCancelPreparationClicked(object? sender, EventArgs e)
    {
        if (await _viewModel.CancelPreparationAsync())
        {
            await CloseAsync(DeviceSelectionResult.CancelPreparation);
        }
    }

    private void OnWindowStopped(object? sender, EventArgs e) => _viewModel.CancelOperations();
    private void OnOpenSettingsClicked(object? sender, EventArgs e) => AppInfo.Current.ShowSettingsUI();

    private async Task CloseAsync(DeviceSelectionResult result)
    {
        if (_closing || _viewModel.IsDisconnecting)
        {
            return;
        }
        _closing = true;
        _viewModel.CancelOperations();
        try
        {
            await Navigation.PopModalAsync();
            _completion.TrySetResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Het apparaatselectiescherm sluiten is mislukt.");
            _viewModel.StatusText = $"Het scherm sluiten is mislukt: {ex.Message}";
            _closing = false;
        }
    }
}
