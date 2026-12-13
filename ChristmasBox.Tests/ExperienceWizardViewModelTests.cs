using ChristmasBox.Controls;
using ChristmasBox.Models;
using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
using Moq;

namespace ChristmasBox.Tests;

public sealed class ExperienceWizardViewModelTests
{
    [Theory]
    [InlineData(0, 0, -100, 8, -1)]
    [InlineData(0, 0, 100, -8, 1)]
    [InlineData(0, 0, 60, 0, 0)]
    [InlineData(0, 0, 100, 80, 0)]
    public void SwipeTrackerAcceptsOnlyPredominantlyHorizontalMovements(
        float startX, float startY, float endX, float endY, int expected)
    {
        var tracker = new WizardSwipeTracker();
        tracker.Start(startX, startY);

        Assert.Equal(expected, tracker.Finish(endX, endY));
        Assert.Equal(0, tracker.Finish(endX, endY));
    }

    [Fact]
    public void SwipeTrackerDoesNotNavigateAfterVerticalScrollOrCancellation()
    {
        var tracker = new WizardSwipeTracker();
        tracker.Start(0, 0);
        tracker.Move(5, 40);
        Assert.Equal(0, tracker.Finish(120, 10));

        tracker.Start(0, 0);
        tracker.Cancel();
        Assert.Equal(0, tracker.Finish(-120, 0));
    }

    [Fact]
    public void ProgressSegmentsFollowNavigationInBothDirections()
    {
        var preferences = CreatePreferences(new Dictionary<string, string>());
        var registry = new ThemeRegistry();
        var themeManager = CreateThemeManager(registry, preferences.Object);
        var experience = new MainViewModel(
            Mock.Of<IBluetoothService>(), Mock.Of<IVideoCatalogService>(), themeManager);
        var wizard = new ExperienceWizardViewModel(
            experience, themeManager, registry);
        var changed = new List<string?>();
        wizard.ProgressSegments[1].PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.Equal(new[] { true, false, false, false, false },
            wizard.ProgressSegments.Select(segment => segment.IsReached));
        wizard.NextStepCommand.Execute(null);
        Assert.Equal(new[] { true, true, false, false, false },
            wizard.ProgressSegments.Select(segment => segment.IsReached));
        wizard.PreviousStepCommand.Execute(null);
        Assert.Equal(new[] { true, false, false, false, false },
            wizard.ProgressSegments.Select(segment => segment.IsReached));
        Assert.Equal(new[] { "IsReached", "IsReached" }, changed);

        wizard.CurrentStep = WizardStep.Summary;
        Assert.All(wizard.ProgressSegments, segment => Assert.True(segment.IsReached));
    }

    [Fact]
    public void WizardRequiresVideoButNotConnectionAndKeepsSelectionsWhenGoingBack()
    {
        var savedPreferences = new Dictionary<string, string>();
        var preferences = CreatePreferences(savedPreferences);
        var registry = new ThemeRegistry();
        var themeManager = CreateThemeManager(registry, preferences.Object);
        var experience = new MainViewModel(
            Mock.Of<IBluetoothService>(),
            Mock.Of<IVideoCatalogService>(),
            themeManager);
        var wizard = new ExperienceWizardViewModel(
            experience, themeManager, registry);

        Assert.False(wizard.PreviousStepCommand.CanExecute(null));
        wizard.HandleBack();
        Assert.Equal(WizardStep.Occasion, wizard.CurrentStep);
        Assert.True(wizard.NextStepCommand.CanExecute(null));
        wizard.NextStepCommand.Execute(null);
        Assert.Equal(WizardStep.Mood, wizard.CurrentStep);
        wizard.NextStepCommand.Execute(null);
        Assert.Equal(WizardStep.Video, wizard.CurrentStep);
        Assert.False(wizard.NextStepCommand.CanExecute(null));
        wizard.NextStepCommand.Execute(null);
        Assert.Equal(WizardStep.Video, wizard.CurrentStep);

        var video = new VideoOption("Gift", "gift.mp4");
        experience.SelectedVideo = video;
        Assert.True(wizard.NextStepCommand.CanExecute(null));
        wizard.NextStepCommand.Execute(null);
        Assert.Equal(WizardStep.PersonalMessage, wizard.CurrentStep);

        experience.EndingTitle = "A special day";
        experience.EndingMessage = "A message just for you.";
        wizard.NextStepCommand.Execute(null);
        Assert.Equal(WizardStep.Summary, wizard.CurrentStep);
        Assert.False(wizard.CanSave);
        wizard.ExperienceName = "For you";
        Assert.True(wizard.CanSave);
        var saved = wizard.CreateDefinition();
        Assert.Equal("A special day", saved.EndingTitle);
        Assert.Equal("A message just for you.", saved.EndingMessage);
        Assert.False(experience.IsConnected);
        Assert.False(wizard.NextStepCommand.CanExecute(null));
        wizard.NextStepCommand.Execute(null);
        Assert.Equal(WizardStep.Summary, wizard.CurrentStep);

        wizard.HandleBack();
        Assert.Equal(WizardStep.PersonalMessage, wizard.CurrentStep);
        Assert.Same(video, experience.SelectedVideo);
        Assert.Equal("A special day", experience.EndingTitle);
    }

    [Fact]
    public void SelectingMoodUpdatesThemeAndPreservesPersonalMessage()
    {
        var savedPreferences = new Dictionary<string, string>
        {
            ["unfold.experience.endingTitle"] = "A surprise",
            ["unfold.experience.endingMessage"] = "Made with love."
        };
        var preferences = CreatePreferences(savedPreferences);
        var registry = new ThemeRegistry();
        var themeManager = CreateThemeManager(registry, preferences.Object);
        themeManager.SetTheme(ThemeCategory.Christmas, ThemeVariant.Luxury);
        var experience = new MainViewModel(
            Mock.Of<IBluetoothService>(),
            Mock.Of<IVideoCatalogService>(),
            themeManager);
        experience.EndingTitle = "A surprise";
        experience.EndingMessage = "Made with love.";
        var wizard = new ExperienceWizardViewModel(experience, themeManager, registry);

        Assert.All(wizard.Occasions, choice =>
            Assert.Equal(registry.Get(choice.Theme.Category, registry.GetVariants(choice.Theme.Category)[0]).BackgroundImage,
                choice.BackgroundImage));
        wizard.SelectChoiceCommand.Execute(wizard.Occasions.Single(
            choice => choice.Theme.Category == ThemeCategory.Birthday));
        Assert.Contains(wizard.Moods, choice => choice.Title == "Verjaardag - Feest"
            && choice.Theme.Variant == ThemeVariant.Party);
        Assert.Equal(ThemeVariant.Luxury, wizard.SelectedMood!.Theme.Variant);
        wizard.NextStepCommand.Execute(null);
        wizard.SelectChoiceCommand.Execute(wizard.Moods.Single(
            choice => choice.Theme.Variant == ThemeVariant.Party));

        Assert.Equal("Birthday.Party", experience.SelectedTheme.Id);
        Assert.Equal("A surprise", experience.EndingTitle);
        Assert.Equal("Made with love.", experience.EndingMessage);
        Assert.Equal(ThemeCategory.Birthday, wizard.SelectedOccasion!.Theme.Category);
        Assert.Equal(ThemeVariant.Party, wizard.SelectedMood!.Theme.Variant);
    }

    [Fact]
    public void WizardBackgroundFollowsMoodSelectionAndStepChanges()
    {
        var registry = new ThemeRegistry();
        var manager = CreateThemeManager(registry, CreatePreferences(new Dictionary<string, string>()).Object);
        var experience = new MainViewModel(
            Mock.Of<IBluetoothService>(), Mock.Of<IVideoCatalogService>(), manager);
        var wizard = new ExperienceWizardViewModel(experience, manager, registry);
        wizard.CurrentStep = WizardStep.Mood;
        var layout = new Grid { BindingContext = wizard };
        manager.Initialize(layout.Resources);
        var background = new Image();
        background.SetDynamicResource(Image.SourceProperty, "ThemeBackgroundImage");
        layout.Children.Add(background);
        var blurredBackground = new Image { IsVisible = false };
        blurredBackground.SetDynamicResource(Image.SourceProperty, "ThemeBlurredBackgroundImage");
        foreach (var stepProperty in new[] { nameof(wizard.IsOccasionStep), nameof(wizard.IsMoodStep) })
        {
            var trigger = new DataTrigger(typeof(Image))
            {
                Binding = new Binding(stepProperty),
                Value = true
            };
            trigger.Setters.Add(new Setter
            {
                Property = Image.IsVisibleProperty,
                Value = true
            });
            blurredBackground.Triggers.Add(trigger);
        }
        layout.Children.Add(blurredBackground);

        wizard.SelectChoiceCommand.Execute(wizard.Moods.Single(choice => choice.Theme.Variant == ThemeVariant.Magic));
        Assert.True(blurredBackground.IsVisible);
        Assert.Equal("theme_02_christmas_magic_blurred.png", Assert.IsType<FileImageSource>(blurredBackground.Source).File);
        Assert.Equal("theme_02_christmas_magic.png", Assert.IsType<FileImageSource>(background.Source).File);

        layout.BindingContext = null;
        wizard.NextStepCommand.Execute(null);
        layout.BindingContext = wizard;
        Assert.False(blurredBackground.IsVisible);
        Assert.Equal("theme_02_christmas_magic.png", Assert.IsType<FileImageSource>(background.Source).File);
    }

    [Fact]
    public void SummaryPreviewUsesTheSelectedThemeAndMessageAndCanBeClosed()
    {
        var preferences = CreatePreferences(new Dictionary<string, string>());
        var registry = new ThemeRegistry();
        var themeManager = CreateThemeManager(registry, preferences.Object);
        var experience = new MainViewModel(
            Mock.Of<IBluetoothService>(),
            Mock.Of<IVideoCatalogService>(),
            themeManager)
        {
            SelectedVideo = new VideoOption("Gift", "gift.mp4"),
            EndingTitle = "For you",
            EndingMessage = "A little surprise."
        };
        var wizard = new ExperienceWizardViewModel(
            experience, themeManager, registry)
        {
            CurrentStep = WizardStep.Summary
        };

        wizard.ShowEndingPreviewCommand.Execute(null);

        Assert.True(wizard.IsEndingPreviewVisible);
        Assert.True(wizard.IsPreviewVideoVisible);
        Assert.True(wizard.IsFullscreenVideoVisible);
        Assert.False(experience.IsReadyForBoxing);
        Assert.Equal(experience.SelectedTheme, wizard.PreviewExperience?.Theme);
        Assert.Equal("For you", wizard.PreviewExperience?.EndingTitle);
        Assert.Equal("A little surprise.", wizard.PreviewExperience?.EndingMessage);

        wizard.CompletePreviewVideo();
        Assert.True(wizard.IsEndingPreviewVisible);
        Assert.False(wizard.IsPreviewVideoVisible);
        Assert.False(wizard.IsFullscreenVideoVisible);
        Assert.False(experience.IsEndingVisible);

        wizard.HandleBack();
        Assert.False(wizard.IsEndingPreviewVisible);
        Assert.Equal(WizardStep.Summary, wizard.CurrentStep);

        wizard.ShowEndingPreviewCommand.Execute(null);
        Assert.True(wizard.IsPreviewVideoVisible);
        wizard.HandleBack();
        wizard.CompletePreviewVideo();
        Assert.False(wizard.IsEndingPreviewVisible);
        Assert.False(wizard.IsPreviewVideoVisible);
        Assert.Equal(WizardStep.Summary, wizard.CurrentStep);

        experience.IsReadyForBoxing = true;
        experience.CurrentState = BoxState.Playing;
        wizard.HandleBack();
        Assert.False(experience.IsReadyForBoxing);
        Assert.Equal(BoxState.Waiting, experience.CurrentState);
        Assert.Equal(WizardStep.Summary, wizard.CurrentStep);
    }

    private static ThemeManager CreateThemeManager(ThemeRegistry registry, IPreferences preferences) =>
        new(registry, preferences, NullLogger<ThemeManager>.Instance);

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
