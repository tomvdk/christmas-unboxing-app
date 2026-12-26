namespace ChristmasBox.Models;

public sealed record ThemeDefinition(
    ThemeCategory Category,
    ThemeVariant Variant,
    string Title,
    string Description,
    string BackgroundImage,
    string PrimaryColor,
    string SecondaryColor,
    string AccentColor,
    string HighlightColor,
    string TextPrimaryColor,
    string TextSecondaryColor,
    string OverlayColor) : IThemeDefinition
{
    public string Id => $"{Category}.{Variant}";
}
