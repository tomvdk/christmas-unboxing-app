using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using AndroidX.Core.View;
using ChristmasBox.Models;

namespace ChristmasBox;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ResizeableActivity = true, LaunchMode = LaunchMode.SingleTask, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private bool _videoMode;
    private bool _keepScreenOn;
    private ScreenOrientation? _previousOrientation;

    public void SetPlaybackOrientation(PlaybackOrientation? orientation)
    {
        if (orientation is not null)
        {
            _previousOrientation ??= RequestedOrientation;
            var requested = orientation.Value switch
            {
                PlaybackOrientation.Portrait => ScreenOrientation.Portrait,
                PlaybackOrientation.Landscape => ScreenOrientation.Landscape,
                _ => throw new ArgumentOutOfRangeException(nameof(orientation), orientation, null)
            };
            if (RequestedOrientation != requested)
            {
                RequestedOrientation = requested;
            }
        }
        else if (_previousOrientation is { } previous)
        {
            RequestedOrientation = previous;
            _previousOrientation = null;
        }
    }

    public void SetVideoMode(bool enabled)
    {
        _videoMode = enabled;
        ApplySystemBars();
    }

    public void SetPlaybackScreenOn(bool enabled)
    {
        _keepScreenOn = enabled;
        var window = Window ?? throw new InvalidOperationException("Het Android-venster is niet beschikbaar.");
        if (enabled)
        {
            window.AddFlags(WindowManagerFlags.KeepScreenOn);
        }
        else
        {
            window.ClearFlags(WindowManagerFlags.KeepScreenOn);
        }
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus)
        {
            ApplySystemBars();
        }
    }

    protected override void OnPause()
    {
        Window?.ClearFlags(WindowManagerFlags.KeepScreenOn);
        base.OnPause();
    }

    protected override void OnResume()
    {
        base.OnResume();
        SetPlaybackScreenOn(_keepScreenOn);
    }

    private void ApplySystemBars()
    {
        var window = Window ?? throw new InvalidOperationException("Het Android-venster is niet beschikbaar.");
        var controller = new WindowInsetsControllerCompat(window, window.DecorView);
        if (_videoMode)
        {
            controller.SystemBarsBehavior = WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
            controller.Hide(WindowInsetsCompat.Type.SystemBars());
        }
        else
        {
            controller.Show(WindowInsetsCompat.Type.SystemBars());
        }
    }
}
