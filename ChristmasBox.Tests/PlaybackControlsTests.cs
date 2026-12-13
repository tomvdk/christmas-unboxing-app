using System.Globalization;
using ChristmasBox.Converters;
using ChristmasBox.Models;
using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Storage;
using Moq;

namespace ChristmasBox.Tests;

public sealed class PlaybackControlsTests
{
    [Theory]
    [InlineData(0, 15, 8)]
    [InlineData(7, 15, 8)]
    [InlineData(8, 15, 8)]
    [InlineData(12, 15, 12)]
    [InlineData(0, 16, 8)]
    [InlineData(0, 1, 1)]
    public void UnboxingVolumeIsAtLeastHalfAndNeverReduced(int current, int maximum, int expected)
    {
        Assert.Equal(expected, MainViewModel.GetUnboxingVolume(current, maximum));
    }

    [Theory]
    [InlineData(PlaybackOrientation.Portrait, "Staand")]
    [InlineData(PlaybackOrientation.Landscape, "Liggend")]
    public void PlaybackOrientationDisplaysInDutch(PlaybackOrientation orientation, string expected)
    {
        var converter = new PlaybackOrientationConverter();

        Assert.Equal(expected, converter.Convert(orientation, typeof(string), null, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(1920, 1080, 0, PlaybackOrientation.Landscape)]
    [InlineData(1920, 1080, 90, PlaybackOrientation.Portrait)]
    [InlineData(1080, 1920, 270, PlaybackOrientation.Landscape)]
    [InlineData(1080, 1920, 180, PlaybackOrientation.Portrait)]
    [InlineData(1000, 1000, 90, null)]
    public void VideoOrientationAccountsForRotation(int width, int height, int rotation, PlaybackOrientation? expected)
    {
        Assert.Equal(expected, VideoCatalogService.DetermineOrientation(width, height, rotation));
    }

    [Theory]
    [InlineData(0, 1080, 0)]
    [InlineData(1920, 1080, 45)]
    public void InvalidVideoDimensionsOrRotationAreRejected(int width, int height, int rotation)
    {
        Assert.Throws<InvalidDataException>(() => VideoCatalogService.DetermineOrientation(width, height, rotation));
    }

    [Fact]
    public async Task VideoDetectionSelectsOrientationAndBlocksWizardUntilComplete()
    {
        var metadata = new TaskCompletionSource<PlaybackOrientation?>();
        var videos = new Mock<IVideoCatalogService>();
        videos.Setup(service => service.GetOrientationAsync("video.mp4")).Returns(metadata.Task);
        var manager = CreateThemeManager();
        var model = new MainViewModel(Mock.Of<IBluetoothService>(), videos.Object, manager);
        var wizard = new ExperienceWizardViewModel(model, manager, new ThemeRegistry()) { CurrentStep = WizardStep.Video };
        var video = new VideoOption("Gift", "gift.mp4", true);
        model.SelectedVideo = video;

        var detection = model.DetectVideoOrientationAsync(video, () => Task.FromResult<string?>("video.mp4"), _ => { });
        Assert.True(model.IsDetectingVideoOrientation);
        Assert.False(model.CanManageOwnVideo);
        Assert.False(wizard.CanGoNext);
        metadata.SetResult(PlaybackOrientation.Landscape);
        await detection;

        Assert.False(model.IsDetectingVideoOrientation);
        Assert.True(model.CanManageOwnVideo);
        Assert.True(wizard.CanGoNext);
        Assert.Equal(PlaybackOrientation.Landscape, model.SelectedPlaybackOrientation);
        wizard.CurrentStep = WizardStep.Summary;
        wizard.ExperienceName = "Gift";
        Assert.Equal(PlaybackOrientation.Landscape, wizard.CreateDefinition().PlaybackOrientation);
    }

    [Fact]
    public async Task DetectionDoesNotOverrideManualChoiceOrANewerVideo()
    {
        var firstMetadata = new TaskCompletionSource<PlaybackOrientation?>();
        var secondMetadata = new TaskCompletionSource<PlaybackOrientation?>();
        var videos = new Mock<IVideoCatalogService>();
        videos.Setup(service => service.GetOrientationAsync("first.mp4")).Returns(firstMetadata.Task);
        videos.Setup(service => service.GetOrientationAsync("second.mp4")).Returns(secondMetadata.Task);
        var model = new MainViewModel(Mock.Of<IBluetoothService>(), videos.Object, CreateThemeManager());
        var first = new VideoOption("First", "first.mp4");
        var second = new VideoOption("Second", "second.mp4");
        model.SelectedVideo = first;
        var firstDetection = model.DetectVideoOrientationAsync(first, () => Task.FromResult<string?>("first.mp4"), _ => { });
        model.SelectedVideo = second;
        var secondDetection = model.DetectVideoOrientationAsync(second, () => Task.FromResult<string?>("second.mp4"), _ => { });

        firstMetadata.SetResult(PlaybackOrientation.Landscape);
        await firstDetection;
        Assert.True(model.IsDetectingVideoOrientation);
        model.SelectedPlaybackOrientation = PlaybackOrientation.Landscape;
        secondMetadata.SetResult(PlaybackOrientation.Portrait);
        await secondDetection;

        Assert.False(model.IsDetectingVideoOrientation);
        Assert.Equal(PlaybackOrientation.Landscape, model.SelectedPlaybackOrientation);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SquareVideoOrMetadataFailureAsksForManualOrientation(bool square)
    {
        var videos = new Mock<IVideoCatalogService>();
        videos.Setup(service => service.GetOrientationAsync("video.mp4")).Returns(square
            ? Task.FromResult<PlaybackOrientation?>(null)
            : Task.FromException<PlaybackOrientation?>(new InvalidDataException("Metadata ontbreekt.")));
        var model = new MainViewModel(Mock.Of<IBluetoothService>(), videos.Object, CreateThemeManager())
        {
            SelectedVideo = new VideoOption("Gift", "gift.mp4"),
            SelectedPlaybackOrientation = PlaybackOrientation.Landscape
        };

        await model.DetectVideoOrientationAsync(model.SelectedVideo, () => Task.FromResult<string?>("video.mp4"), _ => { });

        Assert.False(model.IsDetectingVideoOrientation);
        Assert.Equal(PlaybackOrientation.Landscape, model.SelectedPlaybackOrientation);
        Assert.Contains("Kies zelf een schermrichting", model.StatusText);
    }

    [Fact]
    public void ClosingPlaybackReturnsToTheMenuWithoutLosingTheGiftConfiguration()
    {
        var bluetooth = new Mock<IBluetoothService>();
        var video = new VideoOption("Cadeau", "cadeau.mp4");
        var model = new MainViewModel(bluetooth.Object, Mock.Of<IVideoCatalogService>(), CreateThemeManager())
        {
            SelectedVideo = video,
            SelectedPlaybackOrientation = PlaybackOrientation.Landscape,
            IsConnected = true,
            IsSelectedVideoPrepared = true,
            IsReadyForBoxing = true,
            CurrentState = BoxState.Playing
        };
        model.ShowVideoCloseCommand.Execute(null);
        Assert.True(model.IsVideoCloseVisible);

        model.CancelReadyCommand.Execute(null);

        Assert.True(model.IsStatusVisible);
        Assert.False(model.IsVideoVisible);
        Assert.False(model.IsVideoCloseVisible);
        Assert.False(model.IsReadyForBoxing);
        Assert.Equal(BoxState.Waiting, model.CurrentState);
        Assert.Equal(video, model.SelectedVideo);
        Assert.Equal(PlaybackOrientation.Landscape, model.SelectedPlaybackOrientation);
        Assert.True(model.SetReadyForBoxingCommand.CanExecute(null));
        bluetooth.Verify(item => item.DisconnectAsync(), Times.Never);
    }

    [Theory]
    [InlineData(BoxState.Waiting)]
    [InlineData(BoxState.Starting)]
    public void TappingOutsidePlaybackDoesNotRevealTheVideoCloseButton(BoxState state)
    {
        var model = new MainViewModel(Mock.Of<IBluetoothService>(), Mock.Of<IVideoCatalogService>(), CreateThemeManager())
        {
            CurrentState = state
        };

        model.ShowVideoCloseCommand.Execute(null);

        Assert.False(model.IsVideoCloseVisible);
    }

    [Fact]
    public void ANewOpeningStartsWithTheCloseButtonHidden()
    {
        var model = new MainViewModel(Mock.Of<IBluetoothService>(), Mock.Of<IVideoCatalogService>(), CreateThemeManager())
        {
            CurrentState = BoxState.Playing
        };
        model.ShowVideoCloseCommand.Execute(null);

        model.ResetToWaiting();
        model.CurrentState = BoxState.Playing;

        Assert.True(model.IsVideoVisible);
        Assert.False(model.IsVideoCloseVisible);
    }

    [Fact]
    public void NaturalEndCrossfadesToTheConfiguredExperienceUntilTheBoxCloses()
    {
        var model = CreatePlayingModel();

        Assert.True(model.TryBeginEndingTransition(out var revision));

        Assert.Equal(BoxState.FadingToEnding, model.CurrentState);
        Assert.True(model.IsVideoVisible);
        Assert.True(model.IsEndingVisible);
        Assert.False(model.IsReadyScreenVisible);
        Assert.False(model.TryBeginEndingTransition(out _));
        Assert.True(model.CompleteEndingTransition(revision));
        Assert.Equal(BoxState.ShowingEnding, model.CurrentState);
        Assert.True(model.IsEndingVisible);
        Assert.False(model.IsVideoVisible);
        Assert.False(model.IsStatusVisible);
        Assert.False(model.IsReadyScreenVisible);
        Assert.False(model.CanSelectVideo);
        Assert.Equal("Cadeau", model.CurrentExperience?.VideoName);
        Assert.Equal("Christmas.Cozy", model.CurrentExperience?.Theme.Id);
        model.ShowVideoCloseCommand.Execute(null);
        Assert.False(model.IsVideoCloseVisible);
    }

    [Fact]
    public void EndingCloseButtonIsRevealedByATapOnlyAfterTheEndingAppears()
    {
        var model = CreatePlayingModel();
        Assert.True(model.TryBeginEndingTransition(out var revision));

        model.ShowEndingCloseCommand.Execute(null);
        Assert.False(model.IsEndingCloseVisible);

        Assert.True(model.CompleteEndingTransition(revision));
        Assert.False(model.IsEndingCloseVisible);
        model.ShowEndingCloseCommand.Execute(null);
        Assert.True(model.IsEndingCloseVisible);

        model.HandleBoxEvent(new BoxEventReceivedEventArgs(BoxEventType.BoxClosed, 2));
        Assert.False(model.IsEndingCloseVisible);
    }

    [Theory]
    [InlineData(BoxState.Playing)]
    [InlineData(BoxState.FadingToEnding)]
    [InlineData(BoxState.ShowingEnding)]
    public void BoxClosedCancelsAnyEndingAndPreservesReadinessForTheNextOpening(BoxState state)
    {
        var model = CreatePlayingModel();
        var closedEvents = 0;
        model.BoxClosed += (_, _) => closedEvents++;
        var revision = 0;
        if (state != BoxState.Playing)
        {
            Assert.True(model.TryBeginEndingTransition(out revision));
        }
        if (state == BoxState.ShowingEnding)
        {
            Assert.True(model.CompleteEndingTransition(revision));
        }
        var experience = model.CurrentExperience;

        model.HandleBoxEvent(new BoxEventReceivedEventArgs(BoxEventType.BoxClosed, 2));

        Assert.Equal(1, closedEvents);
        Assert.Equal(BoxState.Waiting, model.CurrentState);
        Assert.True(model.IsReadyForBoxing);
        Assert.True(model.IsReadyScreenVisible);
        Assert.False(model.IsEndingVisible);
        Assert.False(model.IsVideoVisible);
        Assert.True(model.IsSelectedVideoPrepared);
        Assert.Same(experience, model.CurrentExperience);
        Assert.False(model.TryBeginEndingTransition(out _));
        Assert.False(model.CompleteEndingTransition(revision));
    }

    [Theory]
    [InlineData("user-close", false)]
    [InlineData("user-close", true)]
    [InlineData("playback-error", false)]
    [InlineData("playback-error", true)]
    [InlineData("background", false)]
    [InlineData("background", true)]
    public void InterruptedPlaybackCannotShowAnEnding(string interruption, bool duringFade)
    {
        var model = CreatePlayingModel();
        var revision = 0;
        if (duringFade)
        {
            Assert.True(model.TryBeginEndingTransition(out revision));
        }

        switch (interruption)
        {
            case "user-close":
                model.CancelReadyCommand.Execute(null);
                break;
            case "playback-error":
                model.ReportPlaybackFailure("Decoder error");
                break;
            case "background":
                model.CancelReadyMode();
                break;
        }

        Assert.False(model.TryBeginEndingTransition(out _));
        Assert.False(model.CompleteEndingTransition(revision));
        Assert.False(model.IsEndingVisible);
        Assert.False(model.IsVideoVisible);
        Assert.False(model.IsReadyForBoxing);
        Assert.True(model.IsStatusVisible);
        Assert.Equal(BoxState.Waiting, model.CurrentState);
        if (interruption == "playback-error")
        {
            Assert.Contains("Decoder error", model.StatusText);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedOpenDoesNotRestartTheEnding(bool afterFade)
    {
        var model = CreatePlayingModel();
        Assert.True(model.TryBeginEndingTransition(out var revision));
        if (afterFade)
        {
            Assert.True(model.CompleteEndingTransition(revision));
        }
        var state = model.CurrentState;

        model.HandleBoxEvent(new BoxEventReceivedEventArgs(BoxEventType.BoxOpened, 1));

        Assert.Equal(state, model.CurrentState);
        Assert.True(model.IsEndingVisible);
    }

    [Fact]
    public void APreviousFadeCannotCompleteAnEndingForANewOpening()
    {
        var model = CreatePlayingModel();
        Assert.True(model.TryBeginEndingTransition(out var oldRevision));
        model.HandleBoxEvent(new BoxEventReceivedEventArgs(BoxEventType.BoxClosed, 2));
        model.CurrentState = BoxState.Playing;
        Assert.True(model.TryBeginEndingTransition(out var newRevision));

        Assert.False(model.CompleteEndingTransition(oldRevision));
        Assert.Equal(BoxState.FadingToEnding, model.CurrentState);
        Assert.True(model.CompleteEndingTransition(newRevision));
        Assert.Equal(BoxState.ShowingEnding, model.CurrentState);
    }

    [Theory]
    [InlineData(ThemeCategory.Christmas, "Vrolijk kerstfeest", "Ik wens je warme momenten en mooie herinneringen.")]
    [InlineData(ThemeCategory.Birthday, "Gefeliciteerd", "Geniet van je bijzondere dag en vier elk moment.")]
    [InlineData(ThemeCategory.Invitation, "Je bent uitgenodigd", "We kijken ernaar uit je te verwelkomen.")]
    public void ThemeSelectionSuppliesEndingDefaultsAndReadyCapturesTheExperience(
        ThemeCategory category, string title, string message)
    {
        var model = CreateConfiguredModel();

        model.SelectedThemeCategory = category;
        model.SetReadyForBoxingCommand.Execute(null);

        Assert.Equal(title, model.EndingTitle);
        Assert.Equal(message, model.EndingMessage);
        Assert.Equal(title, model.CurrentExperience?.EndingTitle);
        Assert.Equal(message, model.CurrentExperience?.EndingMessage);
        Assert.Equal(model.SelectedTheme, model.CurrentExperience?.Theme);
    }

    [Fact]
    public void PersonalTextSurvivesThemeChangesAndBlankTextUsesTheSelectedThemeDefault()
    {
        var model = CreateConfiguredModel();
        model.EndingTitle = "  Voor jou  ";
        model.EndingMessage = "Een bijzondere avond samen.";
        model.SelectedThemeCategory = ThemeCategory.Invitation;
        Assert.Equal("Een bijzondere avond samen.", model.EndingMessage);
        model.EndingMessage = " ";

        model.SetReadyForBoxingCommand.Execute(null);

        Assert.Equal("Voor jou", model.CurrentExperience?.EndingTitle);
        Assert.Equal("We kijken ernaar uit je te verwelkomen.", model.CurrentExperience?.EndingMessage);
    }

    private static MainViewModel CreateConfiguredModel() =>
        new(Mock.Of<IBluetoothService>(), Mock.Of<IVideoCatalogService>(), CreateThemeManager())
        {
            SelectedVideo = new VideoOption("Cadeau", "cadeau.mp4"),
            IsConnected = true,
            IsSelectedVideoPrepared = true
        };

    private static MainViewModel CreatePlayingModel()
    {
        var model = CreateConfiguredModel();
        model.SetReadyForBoxingCommand.Execute(null);
        model.CurrentState = BoxState.Playing;
        return model;
    }

    private static ThemeManager CreateThemeManager() =>
        new(new ThemeRegistry(), Mock.Of<IPreferences>(), NullLogger<ThemeManager>.Instance);
}
