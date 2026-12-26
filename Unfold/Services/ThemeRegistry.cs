using ChristmasBox.Models;

namespace ChristmasBox.Services;

public sealed class ThemeRegistry
{
    public const string DefaultThemeId = "Christmas.Cozy";

    public IReadOnlyList<IThemeDefinition> Themes { get; } = Array.AsReadOnly<IThemeDefinition>(
    [
        new ThemeDefinition(ThemeCategory.Birthday, ThemeVariant.Celebration,
            "Verjaardag - Klassiek", "Een traditioneel verjaardagsfeest.",
            "theme_01_birthday_celebration.png",
            "#4A86A8", "#6EC5E9", "#FFD166", "#FFF0B3", "#FFFFFF", "#E8F8FF", "#11364A"),
        new ThemeDefinition(ThemeCategory.Birthday, ThemeVariant.Party,
            "Verjaardag - Feest", "Plezier, energie, confetti en een feestelijke sfeer.",
            "theme_02_birthday_party.png",
            "#A239CA", "#00C2CB", "#FFD166", "#FF99C8", "#FFFFFF", "#FFE6FA", "#3B1557"),
        new ThemeDefinition(ThemeCategory.Birthday, ThemeVariant.Luxury,
            "Verjaardag - Luxe", "Een elegante viering voor een bijzondere verjaardag.",
            "theme_03_birthday_luxury.png",
            "#16213E", "#1F3B5A", "#D4AF37", "#F5E6B3", "#FFFFFF", "#ECE6D6", "#0A0F1A"),
        new ThemeDefinition(ThemeCategory.Christmas, ThemeVariant.Cozy,
            "Kerst - Gezellig", "Een warme sfeer bij de open haard, vol familie en kerstherinneringen.",
            "theme_01_christmas_cozy.png",
            "#A34718", "#D68229", "#FFD79A", "#FFF1D6", "#FFFFFF", "#FBE7D2", "#351800"),
        new ThemeDefinition(ThemeCategory.Christmas, ThemeVariant.Magic,
            "Kerst - Magisch", "Een magische winternacht vol verwondering en verwachting.",
            "theme_02_christmas_magic.png",
            "#163A59", "#264E70", "#F4C95D", "#FFF6D5", "#FFFFFF", "#DCEEFF", "#04101F"),
        new ThemeDefinition(ThemeCategory.Christmas, ThemeVariant.Luxury,
            "Kerst - Luxe", "Een stijlvol kerstcadeau.",
            "theme_03_christmas_luxury.png",
            "#0B3D2E", "#145A32", "#D4AF37", "#F5E6B3", "#FFFFFF", "#F4E7C4", "#08130F"),
        new ThemeDefinition(ThemeCategory.Invitation, ThemeVariant.Concert,
            "Uitnodiging - Concert", "De spanning van een concert of theatervoorstelling.",
            "theme_01_invitation_concert.png",
            "#0B132B", "#1C2541", "#D4AF37", "#F5E6B3", "#FFFFFF", "#DCEEFF", "#08111F"),
        new ThemeDefinition(ThemeCategory.Invitation, ThemeVariant.Gala,
            "Uitnodiging - Gala", "Een exclusieve gala-avond.",
            "theme_02_invitation_gala.png",
            "#152238", "#263859", "#F0D58A", "#FFF4D6", "#FFFFFF", "#E8E8E8", "#0B1220"),
        new ThemeDefinition(ThemeCategory.Invitation, ThemeVariant.Premium,
            "Uitnodiging - Exclusief", "Een luxueuze verrassing met een bijzondere onthulling.",
            "theme_03_invitation_premium.png",
            "#1B1464", "#3D348B", "#D4AF37", "#E8D3A9", "#FFFFFF", "#F0EDF9", "#0A0821")
    ]);

    public IReadOnlyList<ThemeCategory> Categories =>
        Array.AsReadOnly(Themes.Select(theme => theme.Category).Distinct().ToArray());

    public IThemeDefinition DefaultTheme => Themes.Single(theme => theme.Id == DefaultThemeId);

    public IThemeDefinition? Find(string? id) => Themes.FirstOrDefault(theme => theme.Id == id);

    public IReadOnlyList<ThemeVariant> GetVariants(ThemeCategory category)
    {
        var variants = Themes.Where(theme => theme.Category == category)
            .Select(theme => theme.Variant).ToArray();
        if (variants.Length == 0)
        {
            throw new ArgumentException($"No themes are registered for {category}.", nameof(category));
        }
        return Array.AsReadOnly(variants);
    }

    public IThemeDefinition Get(ThemeCategory category, ThemeVariant variant) =>
        Themes.FirstOrDefault(theme => theme.Category == category && theme.Variant == variant)
        ?? throw new ArgumentException($"Theme {category}.{variant} is not registered.", nameof(variant));
}
