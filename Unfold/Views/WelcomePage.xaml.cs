using ChristmasBox.ViewModels;
using Microsoft.Maui.Controls.Shapes;

namespace ChristmasBox.Views;

public partial class WelcomePage : ContentPage
{
    private const uint LogoFadeInDuration = 750;
    private const uint TitleFadeInDuration = 1200;
    private const uint TaglineRevealDuration = 1000;
    private const uint TaglineFadeInDuration = 1000;
    private const uint WelcomePauseDuration = 1250;
    private const uint WelcomeFadeOutDuration = 350;
    private bool _hasPlayedIntro;
    private bool _isNavigationStarted;
    private readonly CancellationTokenSource _introCancellation = new();

    public WelcomePage(WelcomeViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_hasPlayedIntro)
        {
            _isNavigationStarted = false;
            await NavigateToMainPageAsync();
            return;
        }

        _hasPlayedIntro = true;
        try
        {
            await PlayIntroAsync(_introCancellation.Token);
        }
        catch (OperationCanceledException) when (_introCancellation.IsCancellationRequested)
        {
        }
    }

    private async Task PlayIntroAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Logo.FadeToAsync(1, LogoFadeInDuration, Easing.CubicInOut);
        cancellationToken.ThrowIfCancellationRequested();
        await Task.WhenAll(AnimateGlowAsync(cancellationToken), RevealTextAsync(cancellationToken));
        await Task.Delay((int)WelcomePauseDuration, cancellationToken);
        await WelcomeContent.FadeToAsync(0, WelcomeFadeOutDuration, Easing.CubicInOut);
        cancellationToken.ThrowIfCancellationRequested();
        await NavigateToMainPageAsync();
    }

    private async Task AnimateGlowAsync(CancellationToken cancellationToken)
    {
        for (var pulse = 0; pulse < 2; pulse++)
        {
            await LogoGlow.FadeToAsync(0.42, 530, Easing.CubicInOut);
            cancellationToken.ThrowIfCancellationRequested();
            await LogoGlow.FadeToAsync(0.12, 530, Easing.CubicInOut);
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    private async Task RevealTextAsync(CancellationToken cancellationToken)
    {
        await BrandTitle.FadeToAsync(1, TitleFadeInDuration, Easing.CubicInOut);
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Delay(120, cancellationToken);
        await RevealTaglineAsync(cancellationToken);
    }

    private async Task RevealTaglineAsync(CancellationToken cancellationToken)
    {
        await WaitForTaglineLayoutAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var width = TaglineReveal.Width;
        var height = TaglineReveal.Height;
        TaglineReveal.Clip = CreateRevealClip(0.1, height);

        var animationCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellationRegistration = cancellationToken.Register(() =>
        {
            this.AbortAnimation("WelcomeTaglineReveal");
            animationCompleted.TrySetCanceled(cancellationToken);
        });
        cancellationToken.ThrowIfCancellationRequested();
        var reveal = new Animation(progress =>
            TaglineReveal.Clip = CreateRevealClip(width * progress, height));
        reveal.Commit(this, "WelcomeTaglineReveal", rate: 16, length: TaglineRevealDuration,
            easing: Easing.CubicInOut, finished: (_, _) =>
            {
                TaglineReveal.Clip = null;
                animationCompleted.TrySetResult();
            });

        await Task.WhenAll(Tagline.FadeToAsync(1, TaglineFadeInDuration, Easing.CubicInOut),
            animationCompleted.Task);
    }

    private static PathGeometry CreateRevealClip(double width, double height)
    {
        var figure = new PathFigure
        {
            StartPoint = new Point(0, 0),
            IsClosed = true
        };
        figure.Segments.Add(new LineSegment { Point = new Point(width, 0) });
        figure.Segments.Add(new LineSegment { Point = new Point(width, height) });
        figure.Segments.Add(new LineSegment { Point = new Point(0, height) });

        return new PathGeometry
        {
            Figures = new PathFigureCollection { figure }
        };
    }

    private async Task WaitForTaglineLayoutAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (TaglineReveal.Width > 0 && TaglineReveal.Height > 0)
        {
            return;
        }

        var layoutCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler sizeChanged = null!;
        sizeChanged = (_, _) =>
        {
            if (TaglineReveal.Width > 0 && TaglineReveal.Height > 0)
            {
                layoutCompleted.TrySetResult();
            }
        };
        TaglineReveal.SizeChanged += sizeChanged;
        using var cancellationRegistration = cancellationToken.Register(() =>
        {
            TaglineReveal.SizeChanged -= sizeChanged;
            layoutCompleted.TrySetCanceled(cancellationToken);
        });
        try
        {
            await layoutCompleted.Task;
        }
        finally
        {
            TaglineReveal.SizeChanged -= sizeChanged;
        }
    }

    private async void OnWelcomeTapped(object? sender, TappedEventArgs e)
    {
        _introCancellation.Cancel();
        WelcomeContent.CancelAnimations();
        Logo.CancelAnimations();
        LogoGlow.CancelAnimations();
        BrandTitle.CancelAnimations();
        Tagline.CancelAnimations();
        this.AbortAnimation("WelcomeTaglineReveal");
        TaglineReveal.Clip = null;
        await NavigateToMainPageAsync();
    }

    private async Task NavigateToMainPageAsync()
    {
        if (_isNavigationStarted)
        {
            return;
        }

        _isNavigationStarted = true;
        await Shell.Current.GoToAsync("//ExperiencesPage", animate: false);
    }
}
