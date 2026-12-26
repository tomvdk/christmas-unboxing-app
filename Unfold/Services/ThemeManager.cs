using ChristmasBox.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;

namespace ChristmasBox.Services;

public sealed class ThemeManager
{
    public const string PreferenceKey = "unfold.experienceTheme";

    private readonly ThemeRegistry _registry;
    private readonly IPreferences _preferences;
    private readonly ResourceDictionary _themeResources = new();
    private ResourceDictionary? _applicationResources;

    public ThemeManager(ThemeRegistry registry, IPreferences preferences, ILogger<ThemeManager> logger)
    {
        _registry = registry;
        _preferences = preferences;
        var savedId = preferences.Get(PreferenceKey, ThemeRegistry.DefaultThemeId);
        var savedTheme = registry.Find(savedId);
        if (savedTheme is null)
        {
            logger.LogWarning("Saved Unfold theme {ThemeId} is unavailable; restoring {DefaultThemeId}.",
                savedId, ThemeRegistry.DefaultThemeId);
            preferences.Set(PreferenceKey, ThemeRegistry.DefaultThemeId);
        }
        CurrentTheme = savedTheme ?? registry.DefaultTheme;
        UpdateResources();
    }

    public IThemeDefinition CurrentTheme { get; private set; }

    public IReadOnlyList<ThemeCategory> Categories => _registry.Categories;

    public IReadOnlyList<ThemeVariant> GetVariants(ThemeCategory category) => _registry.GetVariants(category);

    public (string Title, string Message) GetEndingDefaults() => CurrentTheme.Category switch
    {
        ThemeCategory.Christmas => ("Vrolijk kerstfeest", "Ik wens je warme momenten en mooie herinneringen."),
        ThemeCategory.Birthday => ("Gefeliciteerd", "Geniet van je bijzondere dag en vier elk moment."),
        ThemeCategory.Invitation => ("Je bent uitgenodigd", "We kijken ernaar uit je te verwelkomen."),
        _ => (CurrentTheme.Title, CurrentTheme.Description)
    };

    public ExperienceDefinition CreateExperience(string videoName, string? endingTitle = null,
        string? endingMessage = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoName);
        var defaults = GetEndingDefaults();
        return new ExperienceDefinition(videoName, CurrentTheme,
            string.IsNullOrWhiteSpace(endingTitle) ? defaults.Title : endingTitle.Trim(),
            string.IsNullOrWhiteSpace(endingMessage) ? defaults.Message : endingMessage.Trim());
    }

    public void Initialize(ResourceDictionary applicationResources)
    {
        ArgumentNullException.ThrowIfNull(applicationResources);
        if (ReferenceEquals(_applicationResources, applicationResources))
        {
            return;
        }
        if (_applicationResources is not null)
        {
            throw new InvalidOperationException("The theme manager is already attached to application resources.");
        }
        _applicationResources = applicationResources;
        applicationResources.MergedDictionaries.Add(_themeResources);
    }

    public void SetTheme(ThemeCategory category, ThemeVariant variant)
    {
        var theme = _registry.Get(category, variant);
        if (theme.Id == CurrentTheme.Id)
        {
            return;
        }

        _preferences.Set(PreferenceKey, theme.Id);
        CurrentTheme = theme;
        UpdateResources();
    }

    private void UpdateResources()
    {
        // Keep one dictionary: updating its values notifies existing DynamicResource bindings.
        _themeResources["PrimaryColor"] = Color.FromArgb(CurrentTheme.PrimaryColor);
        _themeResources["SecondaryColor"] = Color.FromArgb(CurrentTheme.SecondaryColor);
        _themeResources["AccentColor"] = Color.FromArgb(CurrentTheme.AccentColor);
        _themeResources["HighlightColor"] = Color.FromArgb(CurrentTheme.HighlightColor);
        _themeResources["TextPrimaryColor"] = Color.FromArgb(CurrentTheme.TextPrimaryColor);
        _themeResources["TextSecondaryColor"] = Color.FromArgb(CurrentTheme.TextSecondaryColor);
        _themeResources["OverlayColor"] = Color.FromArgb(CurrentTheme.OverlayColor);
        _themeResources["MenuSurfaceColor"] = Color.FromArgb(CurrentTheme.OverlayColor).WithAlpha(0.82f);
        _themeResources["ThemeBackgroundImage"] = CurrentTheme.BackgroundImage;
        _themeResources["ThemeBlurredBackgroundImage"] =
            $"{Path.GetFileNameWithoutExtension(CurrentTheme.BackgroundImage)}_blurred.png";
    }
}
