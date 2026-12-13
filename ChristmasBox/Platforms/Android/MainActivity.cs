using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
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
    private float? _playbackBrightness;
    private float? _previousScreenBrightness;
    private ScreenOrientation? _previousOrientation;
    private bool _restoreOrientationAfterPortrait;
    private bool _deviceIsPortrait;
    private PortraitOrientationListener? _portraitOrientationListener;

    internal event Action<MotionEvent>? TouchDispatched;

    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        var handled = base.DispatchTouchEvent(e);
        if (e is not null)
        {
            TouchDispatched?.Invoke(e);
        }
        return handled;
    }

    public void SetPlaybackOrientation(PlaybackOrientation? orientation)
    {
        if (orientation is not null)
        {
            _restoreOrientationAfterPortrait = false;
            _portraitOrientationListener?.Disable();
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
        else if (_restoreOrientationAfterPortrait)
        {
            return;
        }
        else if (_previousOrientation is { } previous)
        {
            _previousOrientation = null;
            RequestedOrientation = previous;
        }
    }

    public void ReturnToPortraitAfterPreview()
    {
        _previousOrientation ??= RequestedOrientation;
        _restoreOrientationAfterPortrait = true;
        _deviceIsPortrait = false;
        _portraitOrientationListener ??= new PortraitOrientationListener(this, OnDeviceOrientationChanged);
        if (_portraitOrientationListener.CanDetectOrientation())
        {
            _portraitOrientationListener.Enable();
        }
        else
        {
            Android.Util.Log.Warn("Unfold", "Schermrichting kan niet automatisch worden gedetecteerd.");
        }
        RequestedOrientation = ScreenOrientation.Portrait;
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        if (_restoreOrientationAfterPortrait && _deviceIsPortrait && newConfig.Orientation == Orientation.Portrait)
        {
            RestoreOrientationAfterPreview();
        }
    }

    private void OnDeviceOrientationChanged(int orientation)
    {
        _deviceIsPortrait = orientation != OrientationEventListener.OrientationUnknown
            && (orientation <= 45 || orientation >= 315);
        if (_restoreOrientationAfterPortrait && _deviceIsPortrait
            && Resources?.Configuration?.Orientation == Orientation.Portrait)
        {
            RestoreOrientationAfterPreview();
        }
    }

    public void CancelPortraitReturn()
    {
        if (_restoreOrientationAfterPortrait)
        {
            RestoreOrientationAfterPreview();
        }
    }

    private void RestoreOrientationAfterPreview()
    {
        _restoreOrientationAfterPortrait = false;
        _portraitOrientationListener?.Disable();
        var previous = _previousOrientation;
        _previousOrientation = null;
        if (previous is { } orientation)
        {
            RequestedOrientation = orientation;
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

    public void SetPlaybackBrightness(float? brightness)
    {
        _playbackBrightness = brightness;
        var window = Window ?? throw new InvalidOperationException("Het Android-venster is niet beschikbaar.");
        var attributes = window.Attributes
            ?? throw new InvalidOperationException("De Android-vensterinstellingen zijn niet beschikbaar.");
        if (brightness is { } value)
        {
            _previousScreenBrightness ??= attributes.ScreenBrightness;
            if (attributes.ScreenBrightness != value)
            {
                attributes.ScreenBrightness = value;
                window.Attributes = attributes;
            }
        }
        else if (_previousScreenBrightness is { } previous)
        {
            attributes.ScreenBrightness = previous;
            window.Attributes = attributes;
            _previousScreenBrightness = null;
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
        _portraitOrientationListener?.Disable();
        Window?.ClearFlags(WindowManagerFlags.KeepScreenOn);
        var restoreBrightnessOnResume = _playbackBrightness;
        SetPlaybackBrightness(null);
        _playbackBrightness = restoreBrightnessOnResume;
        base.OnPause();
    }

    protected override void OnResume()
    {
        base.OnResume();
        SetPlaybackScreenOn(_keepScreenOn);
        if (_playbackBrightness is { } brightness)
        {
            SetPlaybackBrightness(brightness);
        }
        if (_restoreOrientationAfterPortrait && _portraitOrientationListener?.CanDetectOrientation() == true)
        {
            _portraitOrientationListener.Enable();
        }
    }

    protected override void OnDestroy()
    {
        _portraitOrientationListener?.Disable();
        _portraitOrientationListener?.Dispose();
        _portraitOrientationListener = null;
        base.OnDestroy();
    }

    private sealed class PortraitOrientationListener(Context context, Action<int> onOrientationChanged)
        : OrientationEventListener(context)
    {
        public override void OnOrientationChanged(int orientation) => onOrientationChanged(orientation);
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
