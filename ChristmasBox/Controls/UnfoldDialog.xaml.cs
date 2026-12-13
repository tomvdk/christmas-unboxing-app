namespace ChristmasBox.Controls;

public partial class UnfoldDialog : ContentView
{
    private const uint AnimationDuration = 220;
    private TaskCompletionSource<UnfoldDialogResult>? _completion;
    private bool _isClosing;

    public UnfoldDialog() => InitializeComponent();

    public async Task<UnfoldDialogResult> ShowAsync(UnfoldDialogRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_completion is not null || _isClosing)
        {
            throw new InvalidOperationException("Er is al een dialoog geopend.");
        }

        var completion = new TaskCompletionSource<UnfoldDialogResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _completion = completion;
        try
        {
            BindingContext = request;
            InputField.Text = request.InitialValue;
            var availableHeight = (Parent as VisualElement)?.Height ?? 0;
            if (availableHeight > 48)
            {
                DialogSurface.MaximumHeightRequest = availableHeight - 48;
            }
            Backdrop.Opacity = 0;
            DialogSurface.Opacity = 0;
            DialogSurface.Scale = 0.94;
            IsVisible = true;
            await Task.WhenAll(
                Backdrop.FadeToAsync(0.6, AnimationDuration, Easing.CubicOut),
                DialogSurface.FadeToAsync(1, AnimationDuration, Easing.CubicOut),
                DialogSurface.ScaleToAsync(1, AnimationDuration, Easing.CubicOut));
            if (ReferenceEquals(_completion, completion) && !_isClosing && request.HasInput)
            {
                InputField.Focus();
            }
            return await completion.Task;
        }
        catch
        {
            if (ReferenceEquals(_completion, completion))
            {
                CancelImmediately();
            }
            throw;
        }
    }

    public async Task DismissAsync() => await CloseAsync(new UnfoldDialogResult(false, null));

    public void CancelImmediately()
    {
        Backdrop.CancelAnimations();
        DialogSurface.CancelAnimations();
        InputField.Unfocus();
        IsVisible = false;
        BindingContext = null;
        var completion = _completion;
        _completion = null;
        completion?.TrySetResult(new UnfoldDialogResult(false, null));
    }

    private async Task CloseAsync(UnfoldDialogResult result)
    {
        if (_completion is null || _isClosing)
        {
            return;
        }
        _isClosing = true;
        var completion = _completion;
        try
        {
            InputField.Unfocus();
            Backdrop.CancelAnimations();
            DialogSurface.CancelAnimations();
            await Task.WhenAll(
                Backdrop.FadeToAsync(0, AnimationDuration, Easing.CubicIn),
                DialogSurface.FadeToAsync(0, AnimationDuration, Easing.CubicIn),
                DialogSurface.ScaleToAsync(0.94, AnimationDuration, Easing.CubicIn));
            if (ReferenceEquals(_completion, completion))
            {
                IsVisible = false;
                BindingContext = null;
                _completion = null;
                completion.TrySetResult(result);
            }
        }
        finally
        {
            _isClosing = false;
        }
    }

    private async void OnBackdropTapped(object? sender, TappedEventArgs e) => await DismissAsync();

    private async void OnActionClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: UnfoldDialogButton button })
        {
            await CloseAsync(new UnfoldDialogResult(button.IsConfirmed,
                button.IsConfirmed && InputField.IsVisible ? InputField.Text ?? string.Empty : null,
                button));
        }
    }
}
