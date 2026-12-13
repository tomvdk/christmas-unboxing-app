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

    private static void OnCropOrientationChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var view = (EndingScreenView)bindable;
        view.ThemeBackground.CropOrientation = (PlaybackOrientation?)newValue;
    }
}
