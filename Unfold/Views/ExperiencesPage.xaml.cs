using ChristmasBox.Controls;
using ChristmasBox.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SavedExperience = ChristmasBox.Models.Library.ExperienceDefinition;

namespace ChristmasBox.Views;

public partial class ExperiencesPage : ContentPage
{
    private readonly ExperiencesViewModel _viewModel;
    private readonly ExperienceWizardViewModel _wizard;
    private readonly ILogger<ExperiencesPage> _logger;
    private readonly IServiceProvider _services;

    public ExperiencesPage(ExperiencesViewModel viewModel, ExperienceWizardViewModel wizard,
        ILogger<ExperiencesPage> logger, IServiceProvider services)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _wizard = wizard;
        _logger = logger;
        _services = services;
#if DEBUG
        var cameraPocButton = new Button { Text = "Camera PoC" };
        cameraPocButton.SetBinding(Button.IsEnabledProperty, nameof(ExperiencesViewModel.IsNotBusy));
        cameraPocButton.Clicked += OnCameraPocClicked;
        HeaderActions.Children.Add(cameraPocButton);
#endif
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RunAsync(_viewModel.LoadAsync);
    }

    protected override bool OnBackButtonPressed()
    {
        if (DialogHost.IsVisible)
        {
            DismissDialog();
            return true;
        }
        return base.OnBackButtonPressed();
    }

    protected override void OnDisappearing()
    {
        DialogHost.CancelImmediately();
        base.OnDisappearing();
    }

    private async void DismissDialog() => await DialogHost.DismissAsync();

    private async void OnNewClicked(object? sender, EventArgs e) =>
        await RunAsync(() => OpenAsync(null));

    private async void OnReloadClicked(object? sender, EventArgs e) =>
        await RunAsync(_viewModel.LoadAsync);

    private async void OnCameraPocClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//CameraRecordingTestPage");
    }

    private async void OnOpenRequested(object? sender, EventArgs e)
    {
        if (sender is ExperienceCard { BindingContext: ExperienceCardViewModel card })
        {
            await RunAsync(async () =>
            {
                var detail = _services.GetRequiredService<ExperienceDetailPage>();
                detail.SetExperience(card);
                await Shell.Current.GoToAsync("//ExperienceDetailPage");
            });
        }
    }

    private async Task OpenAsync(SavedExperience? experience)
    {
        await _wizard.InitializeAsync(experience);
        await Shell.Current.GoToAsync("//MainPage");
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (_viewModel.IsBusy)
        {
            return;
        }
        _viewModel.IsBusy = true;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ervaringsbibliotheek bijwerken mislukt.");
            await DialogHost.ShowAsync(new UnfoldActionDialog(
                "Verhalen", $"Dat is niet gelukt: {ex.Message}", "OK"));
        }
        finally
        {
            _viewModel.IsBusy = false;
        }
    }
}
