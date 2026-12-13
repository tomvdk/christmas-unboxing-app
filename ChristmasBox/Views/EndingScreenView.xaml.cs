using ChristmasBox.Models;

namespace ChristmasBox.Views;

public partial class EndingScreenView : ContentView
{
    public static readonly BindableProperty CropOrientationProperty = BindableProperty.Create(
        nameof(CropOrientation),
        typeof(PlaybackOrientation?),
        typeof(EndingScreenView),
        default(PlaybackOrientation?),
        propertyChanged: OnCropOrientationChanged);

    public EndingScreenView()
    {
        InitializeComponent();
    }

    public PlaybackOrientation? CropOrientation
    {
        get => (PlaybackOrientation?)GetValue(CropOrientationProperty);
        set => SetValue(CropOrientationProperty, value);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0)
        {
            return;
        }

        var textWidth = Math.Max(0, Math.Min(640, width - 64));
        if (EndingTextScroll.WidthRequest != textWidth)
        {
            // Wrap text to the visible scroll viewport, not a wider measured child.
            EndingTextScroll.WidthRequest = textWidth;
            EndingText.WidthRequest = textWidth;
        }
    }

    private static void OnCropOrientationChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var view = (EndingScreenView)bindable;
        view.ThemeBackground.CropOrientation = (PlaybackOrientation?)newValue;
    }
}
