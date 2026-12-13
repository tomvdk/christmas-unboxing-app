using ChristmasBox.Models;
using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;
using Moq;

namespace ChristmasBox.Tests;

public sealed class ThemeManagerTests
{
    [Fact]
    public void EnabledPrimaryButtonsKeepTextContrastAcrossThemes()
    {
        static double Luminance(Color color)
        {
            static double Linear(double value) => value <= 0.04045
                ? value / 12.92
                : Math.Pow((value + 0.055) / 1.055, 2.4);
            return 0.2126 * Linear(color.Red) + 0.7152 * Linear(color.Green)
                + 0.0722 * Linear(color.Blue);
        }

        foreach (var theme in new ThemeRegistry().Themes)
        {
            var background = Luminance(Color.FromArgb(theme.AccentColor));
            var text = Luminance(Color.FromArgb(theme.OverlayColor));
            var contrast = (Math.Max(background, text) + 0.05) / (Math.Min(background, text) + 0.05);
            Assert.True(contrast >= 4.5, $"{theme.Id} heeft contrast {contrast:F2}:1");
        }
    }

    [Fact]
    public void ThemeBackgroundAndTranslucentPanelsFollowTheSelectedTheme()
    {
        var manager = CreateManager(CreatePreferences(new Dictionary<string, string>()));
        var layout = new Grid();
        manager.Initialize(layout.Resources);
        var background = new Image();
        background.SetDynamicResource(Image.SourceProperty, "ThemeBackgroundImage");
        layout.Children.Add(background);
        var blurredBackground = new Image();
        blurredBackground.SetDynamicResource(Image.SourceProperty, "ThemeBlurredBackgroundImage");
        layout.Children.Add(blurredBackground);
        var panel = new Border();
        panel.SetDynamicResource(Border.BackgroundColorProperty, "MenuSurfaceColor");
        layout.Children.Add(panel);

        Assert.Equal("theme_01_christmas_cozy.png",
            Assert.IsType<FileImageSource>(background.Source).File);
        Assert.Equal("theme_01_christmas_cozy_blurred.png",
            Assert.IsType<FileImageSource>(blurredBackground.Source).File);
        Assert.Equal(Color.FromArgb("#351800").WithAlpha(0.82f), panel.BackgroundColor);

        manager.SetTheme(ThemeCategory.Birthday, ThemeVariant.Party);

        Assert.Equal("theme_02_birthday_party.png",
            Assert.IsType<FileImageSource>(background.Source).File);
        Assert.Equal("theme_02_birthday_party_blurred.png",
            Assert.IsType<FileImageSource>(blurredBackground.Source).File);
        Assert.Equal(Color.FromArgb("#3B1557").WithAlpha(0.82f), panel.BackgroundColor);
    }

    [Fact]
    public void SwitchingThemeUpdatesTheActiveDictionaryAndRestoresTheChoiceAfterRestart()
    {
        var saved = new Dictionary<string, string>();
        var preferences = CreatePreferences(saved);
        var manager = CreateManager(preferences);
        var resources = new ResourceDictionary { ["PlaybackBackgroundColor"] = Colors.Black };
        var unrelated = new ResourceDictionary { ["ExistingStyle"] = "unchanged" };
        resources.MergedDictionaries.Add(unrelated);
        manager.Initialize(resources);
        manager.Initialize(resources);
        var active = resources.MergedDictionaries.Last();
        var previewTitle = new Label();
        previewTitle.SetDynamicResource(Label.TextColorProperty, "AccentColor");
        var layout = new Grid { Resources = resources };
        layout.Children.Add(previewTitle);

        manager.SetTheme(ThemeCategory.Birthday, ThemeVariant.Party);

        Assert.Equal(Color.FromArgb("#FFD166"), previewTitle.TextColor);
        Assert.Equal(Color.FromArgb("#A239CA"), resources["PrimaryColor"]);
        Assert.Equal(Color.FromArgb("#3B1557"), resources["OverlayColor"]);
        Assert.Equal("theme_02_birthday_party.png", resources["ThemeBackgroundImage"]);
        Assert.Equal(Colors.Black, resources["PlaybackBackgroundColor"]);
        Assert.Equal("unchanged", resources["ExistingStyle"]);
        Assert.Equal(2, resources.MergedDictionaries.Count);
        Assert.Same(active, resources.MergedDictionaries.Last());
        Assert.Equal("Birthday.Party", saved[ThemeManager.PreferenceKey]);
        var restarted = CreateManager(preferences);
        Assert.Equal(manager.CurrentTheme, restarted.CurrentTheme);
    }

    [Fact]
    public void UnavailableSavedThemeIsLoggedAndReplacedWithTheCompatibleDefault()
    {
        var saved = new Dictionary<string, string> { [ThemeManager.PreferenceKey] = "Wedding.OldTheme" };
        var preferences = CreatePreferences(saved);
        var logger = new Mock<ILogger<ThemeManager>>();

        var manager = new ThemeManager(new ThemeRegistry(), preferences.Object, logger.Object);

        Assert.Equal(ThemeRegistry.DefaultThemeId, manager.CurrentTheme.Id);
        Assert.Equal(ThemeRegistry.DefaultThemeId, saved[ThemeManager.PreferenceKey]);
        var warning = Assert.Single(logger.Invocations, call => call.Method.Name == "Log");
        Assert.Equal(LogLevel.Warning, warning.Arguments[0]);
        var state = warning.Arguments[2];
        Assert.NotNull(state);
        Assert.Contains("Wedding.OldTheme", state.ToString());
    }

    [Fact]
    public void UnsupportedCombinationCannotChangeTheActiveThemeOrSavedChoice()
    {
        var saved = new Dictionary<string, string>();
        var manager = CreateManager(CreatePreferences(saved));
        var initial = manager.CurrentTheme;
        var resources = new ResourceDictionary();
        manager.Initialize(resources);
        var initialColor = resources["PrimaryColor"];

        Assert.Throws<ArgumentException>(() =>
            manager.SetTheme(ThemeCategory.Invitation, ThemeVariant.Luxury));
        Assert.Throws<ArgumentException>(() => manager.GetVariants(ThemeCategory.Wedding));

        Assert.Same(initial, manager.CurrentTheme);
        Assert.Equal(initialColor, resources["PrimaryColor"]);
        Assert.Empty(saved);
        Assert.DoesNotContain(ThemeCategory.Wedding, manager.Categories);
    }

    [Fact]
    public void EverySupportedThemeHasACompleteRuntimePaletteAndPackagedArtwork()
    {
        var registry = new ThemeRegistry();
        var manager = CreateManager(CreatePreferences(new Dictionary<string, string>()));
        var resources = new ResourceDictionary { ["PlaybackBackgroundColor"] = Colors.Black };
        manager.Initialize(resources);
        var artworkRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            @"..\..\..\..\ChristmasBox\Resources\Themes"));
        string[] paletteKeys =
        [
            "PrimaryColor", "SecondaryColor", "AccentColor", "HighlightColor",
            "TextPrimaryColor", "TextSecondaryColor", "OverlayColor"
        ];

        foreach (var theme in registry.Themes)
        {
            manager.SetTheme(theme.Category, theme.Variant);
            Assert.All(paletteKeys, key => Assert.IsType<Color>(resources[key]));
            Assert.Equal(Colors.Black, resources["PlaybackBackgroundColor"]);
            Assert.Equal(theme.BackgroundImage, resources["ThemeBackgroundImage"]);
            var filename = theme.BackgroundImage["theme_".Length..];
            Assert.True(File.Exists(Path.Combine(artworkRoot, theme.Category.ToString(), filename)), filename);
            var blurredName = $"{Path.GetFileNameWithoutExtension(filename)}_blurred.png";
            Assert.Equal($"theme_{blurredName}", resources["ThemeBlurredBackgroundImage"]);
            Assert.True(File.Exists(Path.Combine(artworkRoot, "Blurred", theme.Category.ToString(), blurredName)),
                blurredName);
        }
        Assert.Equal(9, registry.Themes.Select(theme => theme.Id).Distinct().Count());
        Assert.Single(resources.MergedDictionaries);
    }

    [Fact]
    public void CategoryChangesSelectACompatibleVariantWithoutChangingTheGiftWorkflow()
    {
        var manager = CreateManager(CreatePreferences(new Dictionary<string, string>()));
        var bluetooth = new Mock<IBluetoothService>();
        var video = new VideoOption("Gift", "gift.mp4");
        var model = new MainViewModel(bluetooth.Object, Mock.Of<IVideoCatalogService>(), manager)
        {
            SelectedVideo = video,
            IsConnected = true,
            IsSelectedVideoPrepared = true,
            SelectedPlaybackOrientation = PlaybackOrientation.Landscape
        };

        model.SelectedThemeCategory = ThemeCategory.Birthday;
        Assert.Equal(ThemeVariant.Celebration, model.SelectedThemeVariant);
        model.SelectedThemeVariant = ThemeVariant.Party;
        model.SelectedThemeCategory = ThemeCategory.Invitation;

        Assert.Equal(ThemeVariant.Concert, model.SelectedThemeVariant);
        Assert.Equal("Invitation.Concert", model.SelectedTheme.Id);
        Assert.Equal(manager.CurrentTheme, model.SelectedTheme);
        Assert.DoesNotContain(ThemeVariant.Luxury, model.ThemeVariants);
        Assert.Equal(video, model.SelectedVideo);
        Assert.True(model.IsSelectedVideoPrepared);
        Assert.Equal(PlaybackOrientation.Landscape, model.SelectedPlaybackOrientation);
        Assert.True(model.SetReadyForBoxingCommand.CanExecute(null));
        model.SetReadyForBoxingCommand.Execute(null);
        Assert.True(model.IsReadyScreenVisible);
        Assert.False(model.CanSelectVideo);
        bluetooth.Verify(item => item.DisconnectAsync(), Times.Never);
    }

    [Fact]
    public void SharedLuxuryVariantSurvivesCategoryChangesAndTransientPickerClears()
    {
        var manager = CreateManager(CreatePreferences(new Dictionary<string, string>()));
        var model = new MainViewModel(Mock.Of<IBluetoothService>(), Mock.Of<IVideoCatalogService>(), manager);
        model.SelectedThemeVariant = ThemeVariant.Luxury;

        model.SelectedThemeCategory = ThemeCategory.Birthday;

        Assert.Equal(ThemeVariant.Luxury, model.SelectedThemeVariant);
        Assert.Equal("Birthday.Luxury", model.SelectedTheme.Id);
        model.SelectedThemeCategory = ThemeCategory.Christmas;
        model.SelectedThemeVariant = ThemeVariant.Celebration;
        Assert.Equal(ThemeVariant.Luxury, model.SelectedThemeVariant);
        Assert.Equal("Christmas.Luxury", model.SelectedTheme.Id);
    }

    private static ThemeManager CreateManager(Mock<IPreferences> preferences) =>
        new(new ThemeRegistry(), preferences.Object, NullLogger<ThemeManager>.Instance);

    private static Mock<IPreferences> CreatePreferences(Dictionary<string, string> saved)
    {
        var preferences = new Mock<IPreferences>();
        preferences.Setup(item => item.Get(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns((string key, string defaultValue, string? sharedName) =>
                saved.TryGetValue(key, out var value) ? value : defaultValue);
        preferences.Setup(item => item.Set(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Callback((string key, string value, string? sharedName) => saved[key] = value);
        return preferences;
    }
}
