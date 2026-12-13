namespace ChristmasBox.Models;

public interface IThemeDefinition
{
    string Id { get; }
    ThemeCategory Category { get; }
    ThemeVariant Variant { get; }
    string Title { get; }
    string Description { get; }
    string BackgroundImage { get; }
    string PrimaryColor { get; }
    string SecondaryColor { get; }
    string AccentColor { get; }
    string HighlightColor { get; }
    string TextPrimaryColor { get; }
    string TextSecondaryColor { get; }
    string OverlayColor { get; }
}
