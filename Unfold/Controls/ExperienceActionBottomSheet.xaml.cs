using ChristmasBox.ViewModels;

namespace ChristmasBox.Controls;

public partial class ExperienceActionBottomSheet : ContentView
{
    private const uint AnimationDuration = 250;
    private bool _isClosing;

    public ExperienceActionBottomSheet() => InitializeComponent();

    public event EventHandler<ExperienceActionItem>? ActionRequested;

    public async Task ShowAsync(ExperienceActionBottomSheetViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (IsVisible || _isClosing)
        {
            return;
        }

        var height = (Parent as VisualElement)?.Height ?? 0;
        if (height <= 0)
        {
            throw new InvalidOperationException("Het menu kan nog niet worden weergegeven.");
        }
        BindingContext = viewModel;
        SheetSurface.MaximumHeightRequest = height;
        SheetSurface.TranslationY = height;
        Backdrop.Opacity = 0;
        IsVisible = true;
        await Task.WhenAll(
            Backdrop.FadeToAsync(0.6, AnimationDuration, Easing.CubicOut),
            SheetSurface.TranslateToAsync(0, 0, AnimationDuration, Easing.CubicOut));
    }

    public async Task<bool> DismissAsync()
    {
        if (!IsVisible || _isClosing)
        {
            return false;
        }

        _isClosing = true;
        try
        {
            Backdrop.CancelAnimations();
            SheetSurface.CancelAnimations();
            var height = Math.Max(Height, SheetSurface.Height);
            await Task.WhenAll(
                Backdrop.FadeToAsync(0, AnimationDuration, Easing.CubicIn),
                SheetSurface.TranslateToAsync(0, height, AnimationDuration, Easing.CubicIn));
            IsVisible = false;
            BindingContext = null;
            return true;
        }
        finally
        {
            _isClosing = false;
        }
    }

    private async void OnBackdropTapped(object? sender, TappedEventArgs e) => await DismissAsync();

    private async void OnActionClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: ExperienceActionItem action } && await DismissAsync())
        {
            ActionRequested?.Invoke(this, action);
        }
    }
}
