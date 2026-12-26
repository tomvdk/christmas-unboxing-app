using System.Globalization;
using Unfold.Models;
using Microsoft.Maui.Controls;

namespace Unfold.Converters;

public sealed class PlaybackOrientationConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value switch
        {
            PlaybackOrientation.Portrait => "Staand",
            PlaybackOrientation.Landscape => "Liggend",
            _ => throw new ArgumentException("Expected a valid playback orientation.", nameof(value))
        };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
