using ChristmasBox.Controls;
using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ChristmasBox.Views;

public partial class ExperienceDetailPage : ContentPage
{
    private ExperienceDetailViewModel? _viewModel;
    private readonly IVideoCatalogService _videos;
    private readonly ExperiencesViewModel _library;
    private readonly ExperienceWizardViewModel _wizard;
    private readonly ThemeManager _themes;
    private readonly IServiceProvider _services;
    private readonly ILogger<ExperienceDetailPage> _logger;
    private bool _hasLoadedVideo;
    private bool _hidePreparationOverlayOnReturn;
    private bool _isActive;

    public ExperienceDetailPage(IVideoCatalogService videos,
        ExperiencesViewModel library, ExperienceWizardViewModel wizard, ThemeManager themes,
        IServiceProvider services, ILogger<ExperienceDetailPage> logger)
    {
        InitializeComponent();
        _videos = videos;
        _library = library;
        _wizard = wizard;
        _themes = themes;
        _services = services;
        _logger = logger;
    }

    private ExperienceDetailViewModel ViewModel => _viewModel
        ?? throw new InvalidOperationException("Er is geen verhaal geselecteerd.");

    public void SetExperience(ExperienceCardViewModel card)
    {
        if (_isActive)
        {
            throw new InvalidOperationException("Er is al een verhaal geopend.");
        }
        _viewModel = new ExperienceDetailViewModel(card, _videos);
        BindingContext = _viewModel;
        _hasLoadedVideo = false;
        _hidePreparationOverlayOnReturn = false;
        PreparationTransitionOverlay.IsVisible = false;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isActive = true;
        if (_hidePreparationOverlayOnReturn)
        {
            _hidePreparationOverlayOnReturn = false;
            PreparationTransitionOverlay.IsVisible = false;
        }
        if (!_hasLoadedVideo)
        {
            _hasLoadedVideo = true;
            await RunAsync(async () =>
            {
                try
                {
                    await ViewModel.LoadVideoAsync();
                }
                catch
                {
                    ViewModel.VideoName = "Video laden mislukt";
                    throw;
                }
            });
        }
    }

    protected override void OnDisappearing()
    {
        _isActive = false;
        DialogHost.CancelImmediately();
        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed()
    {
        if (DialogHost.IsVisible)
        {
            DismissDialog();
            return true;
        }
        if (!ViewModel.IsBusy && !PreparationTransitionOverlay.IsVisible)
        {
            ReturnFromBack();
        }
        return true;
    }

    private async void DismissDialog() => await DialogHost.DismissAsync();

    private async void ReturnFromBack() => await RunAsync(ReturnToLibraryAsync);

    private async Task ReturnToLibraryAsync() => await Shell.Current.GoToAsync("//ExperiencesPage");

    private async void OnBackClicked(object? sender, EventArgs e) =>
        await RunAsync(ReturnToLibraryAsync);

    private async void OnEditClicked(object? sender, EventArgs e) =>
        await RunAsync(async () =>
        {
            var navigated = false;
            PreparationTransitionMessage.Text = "Je verhaal openen…";
            PreparationTransitionOverlay.Opacity = 0;
            PreparationTransitionOverlay.IsVisible = true;
            try
            {
                await PreparationTransitionOverlay.FadeToAsync(1, 120, Easing.CubicOut);
                await _wizard.InitializeAsync(ViewModel.Card.Experience);
                await Shell.Current.GoToAsync("//MainPage");
                navigated = true;
            }
            finally
            {
                if (navigated)
                {
                    _hidePreparationOverlayOnReturn = true;
                }
                else
                {
                    PreparationTransitionOverlay.IsVisible = false;
                }
            }
        });

    private async void OnDuplicateClicked(object? sender, EventArgs e) =>
        await RunAsync(async () =>
        {
            await _library.DuplicateAsync(ViewModel.Card.Experience);
            await ReturnToLibraryAsync();
        });

    private async void OnDeleteClicked(object? sender, EventArgs e) =>
        await RunAsync(async () =>
        {
            var result = await DialogHost.ShowAsync(new UnfoldConfirmationDialog(
                "Verhaal verwijderen?", "Dit verhaal wordt definitief verwijderd. Je video blijft bewaard.",
                "Annuleren", "Verwijderen", isDestructive: true));
            if (result.IsConfirmed)
            {
                await _library.DeleteAsync(ViewModel.Card.Experience);
                await ReturnToLibraryAsync();
            }
        });

    private async void OnPrepareClicked(object? sender, EventArgs e) =>
        await RunAsync(async () =>
        {
            var previousTheme = _themes.CurrentTheme;
            var connected = false;
            var navigated = false;
            try
            {
                var experience = ViewModel.Card.Experience;
                _themes.SetTheme(experience.ThemeCategory, experience.ThemeVariant);
                PreparationTransitionMessage.Text = "Je verhaal voorbereiden…";
                PreparationTransitionOverlay.Opacity = 1;
                PreparationTransitionOverlay.IsVisible = true;
                var selection = _services.GetRequiredService<DeviceSelectionPage>();
                selection.ShowPreparationProgress();
                await Navigation.PushModalAsync(selection);
                var selectionResult = await selection.Completion;
                connected = selectionResult == DeviceSelectionResult.Connected;
                if (!connected)
                {
                    if (selectionResult == DeviceSelectionResult.CancelPreparation)
                    {
                        await ReturnToLibraryAsync();
                        navigated = true;
                    }
                    return;
                }

                await _wizard.InitializeAsync(experience);
                if (_wizard.Experience.SelectedVideo is null)
                {
                    throw new InvalidOperationException(_wizard.Experience.StatusText);
                }

                var page = _services.GetRequiredService<MainPage>();
                page.RequestReadyForBoxing();
                try
                {
                    await Shell.Current.GoToAsync("//MainPage");
                    navigated = true;
                }
                catch
                {
                    page.CancelReadyRequest();
                    throw;
                }
            }
            finally
            {
                if (navigated)
                {
                    _hidePreparationOverlayOnReturn = true;
                }
                else
                {
                    PreparationTransitionOverlay.IsVisible = false;
                }
                if (!connected)
                {
                    _themes.SetTheme(previousTheme.Category, previousTheme.Variant);
                }
            }
        });

    private async Task RunAsync(Func<Task> action)
    {
        var viewModel = ViewModel;
        if (viewModel.IsBusy)
        {
            return;
        }
        viewModel.IsBusy = true;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Actie voor ervaring mislukt.");
            await DialogHost.ShowAsync(new UnfoldActionDialog("Verhaal",
                $"Dat is niet gelukt: {ex.Message}", "OK"));
        }
        finally
        {
            viewModel.IsBusy = false;
        }
    }
}
