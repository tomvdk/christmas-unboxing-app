using System.ComponentModel;
using ChristmasBox.Models;

namespace ChristmasBox.Controls;

public sealed class ThemeArtworkImage : Image
{
#if ANDROID
    private Android.Widget.ImageView? _nativeImage;
#endif

    public static readonly BindableProperty CropOrientationProperty = BindableProperty.Create(
        nameof(CropOrientation),
        typeof(PlaybackOrientation?),
        typeof(ThemeArtworkImage),
        default(PlaybackOrientation?),
        propertyChanged: OnCropOrientationChanged);

    public ThemeArtworkImage()
    {
        SizeChanged += (_, _) => QueueArtworkCrop();
        HandlerChanged += OnHandlerChanged;
        PropertyChanged += OnImagePropertyChanged;
    }

    public PlaybackOrientation? CropOrientation
    {
        get => (PlaybackOrientation?)GetValue(CropOrientationProperty);
        set => SetValue(CropOrientationProperty, value);
    }

    private static void OnCropOrientationChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((ThemeArtworkImage)bindable).QueueArtworkCrop();

    private void OnHandlerChanged(object? sender, EventArgs args)
    {
#if ANDROID
        if (_nativeImage is not null)
        {
            _nativeImage.LayoutChange -= OnNativeLayoutChanged;
        }

        _nativeImage = Handler?.PlatformView as Android.Widget.ImageView;
        if (_nativeImage is not null)
        {
            _nativeImage.LayoutChange += OnNativeLayoutChanged;
        }
#endif
        QueueArtworkCrop();
    }

#if ANDROID
    private void OnNativeLayoutChanged(object? sender, Android.Views.View.LayoutChangeEventArgs args) =>
        ApplyArtworkCrop();
#endif

    private void OnImagePropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(Source) or nameof(IsLoading))
        {
            QueueArtworkCrop();
        }
    }

    private void QueueArtworkCrop()
    {
        ApplyArtworkCrop();
#if ANDROID
        if (_nativeImage is { } image)
        {
            image.Post(() =>
            {
                if (ReferenceEquals(_nativeImage, image))
                {
                    ApplyArtworkCrop();
                }
            });
        }
#endif
    }

    private void ApplyArtworkCrop()
    {
#if ANDROID
        if (Handler?.PlatformView is not Android.Widget.ImageView platformImage
            || platformImage.Drawable is not { IntrinsicWidth: > 0, IntrinsicHeight: > 0 } artwork
            || platformImage.Width <= 0 || platformImage.Height <= 0)
        {
            return;
        }

        var width = platformImage.Width;
        var height = platformImage.Height;
        var scale = Math.Max((float)width / artwork.IntrinsicWidth,
            (float)height / artwork.IntrinsicHeight);
        var renderedWidth = artwork.IntrinsicWidth * scale;
        var renderedHeight = artwork.IntrinsicHeight * scale;
        var isPortrait = CropOrientation is { } orientation
            ? orientation == PlaybackOrientation.Portrait
            : width < height;
        var translateX = isPortrait
            ? 0
            : CalculateLandscapeTranslation(width, renderedWidth);
        var translateY = (height - renderedHeight) / 2f;
        var matrix = new Android.Graphics.Matrix();
        matrix.SetValues(
        [
            scale, 0, translateX,
            0, scale, translateY,
            0, 0, 1
        ]);
        platformImage.SetScaleType(Android.Widget.ImageView.ScaleType.Matrix);
        platformImage.ImageMatrix = matrix;
#endif
    }

    internal static float CalculateLandscapeTranslation(int width, float renderedWidth) =>
        Math.Clamp(width / 2f - renderedWidth / 2f, Math.Min(width - renderedWidth, 0), 0);
}
