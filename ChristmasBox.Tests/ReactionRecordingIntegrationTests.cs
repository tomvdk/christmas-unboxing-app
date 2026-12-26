using System.Collections.Concurrent;
using ChristmasBox.Controls;
using ChristmasBox.Models;
using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Storage;
using Moq;

namespace ChristmasBox.Tests;

public sealed class ReactionRecordingIntegrationTests
{
    [Fact]
    public async Task VideoOnlyNeverChecksMicrophonePermission()
    {
        var fixture = new Fixture(microphonePermissionCheck: () =>
            throw new InvalidOperationException("Video-only must not access the microphone."));
        var plan = fixture.Enqueue();
        fixture.Approve();
        Assert.True(await fixture.Coordinator.VerifyReadyPreflightAsync());
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(ReactionRecordingMode.VideoOnly, plan.Options!.Mode);
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        Assert.Equal("● REC", fixture.Coordinator.IndicatorText);
        fixture.Close();
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
    }

    [Fact]
    public async Task AudioRequiresExplicitConsentAndGrantedPermission()
    {
        var permission = false;
        var fixture = new Fixture(microphonePermissionCheck: () => Task.FromResult(permission));
        Assert.Throws<ArgumentException>(() => fixture.Coordinator.ApprovePreflight(true,
            () => Task.FromResult(true), new(ReactionRecordingMode.VideoWithAudio)));
        fixture.Coordinator.ApprovePreflight(true, () => Task.FromResult(true),
            new(ReactionRecordingMode.VideoWithAudio, MicrophoneConsent: true));
        Assert.False(await fixture.Coordinator.VerifyReadyPreflightAsync());
        permission = true;
        Assert.True(await fixture.Coordinator.VerifyReadyPreflightAsync());
        permission = false;
        fixture.Open();
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Unavailable);
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Never);
        fixture.Close();
    }

    [Fact]
    public async Task AudioClosePublishesAndNextPreparationDefaultsToVideoOnly()
    {
        var published = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fixture = new Fixture(publishRecording: (_, path) =>
        {
            published.TrySetResult(path);
            return Task.FromResult("content://gallery/recording");
        });
        var audio = fixture.Enqueue();
        fixture.Coordinator.ApprovePreflight(true, () => Task.FromResult(true),
            new(ReactionRecordingMode.VideoWithAudio, MicrophoneConsent: true));
        fixture.Open();
        await audio.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(ReactionRecordingMode.VideoWithAudio, audio.Options!.Mode);
        Assert.True(audio.Options.MicrophoneConsent);
        audio.StartResult.SetResult(new(audio.Id, ReactionRecordingStatus.Started, audio.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        Assert.Equal("● REC", fixture.Coordinator.IndicatorText);
        fixture.Close();
        await audio.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        audio.StopResult.SetResult(new(audio.Id, ReactionRecordingStatus.Completed, audio.Path));
        Assert.Equal(audio.Path, await published.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);

        fixture.Coordinator.EndPreparation();
        fixture.Approve();
        var video = fixture.Enqueue();
        fixture.Open();
        await video.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(ReactionRecordingMode.VideoOnly, video.Options!.Mode);
        Assert.False(video.Options.MicrophoneConsent);
        video.StartResult.SetResult(new(video.Id, ReactionRecordingStatus.Started, video.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Model.CancelReadyMode();
        await video.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        video.StopResult.SetResult(new(video.Id, ReactionRecordingStatus.Completed, video.Path));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
    }

    [Fact]
    public async Task AudioFailureDoesNotPublishOrInterruptPlayback()
    {
        var publications = 0;
        var mediaVolume = 3;
        var fixture = new Fixture(publishRecording: (_, _) =>
        {
            Interlocked.Increment(ref publications);
            return Task.FromResult("content://gallery/recording");
        });
        using var volume = new UnboxingVolumeSession(fixture.Model, () => mediaVolume,
            () => 10, value => mediaVolume = value, NullLogger.Instance);
        var plan = fixture.Enqueue();
        fixture.Coordinator.ApprovePreflight(true, () => Task.FromResult(true),
            new(ReactionRecordingMode.VideoWithAudio, MicrophoneConsent: true));
        fixture.Open();
        volume.Begin();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Recorder.Raise(x => x.RecordingFailed += null, fixture.Recorder.Object,
            new ReactionRecordingOutcome(plan.Id, ReactionRecordingStatus.Failed, Error: "audio source error"));
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Failed, Error: "audio source error"));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        Assert.Equal(0, publications);
        Assert.Equal(BoxState.Playing, fixture.Model.CurrentState);
        Assert.True(fixture.Model.IsReadyForBoxing);
        Assert.Equal(7, mediaVolume);
        fixture.Close();
        Assert.Equal(3, mediaVolume);
    }

    [Fact]
    public async Task AudioInitializationFailureIsReportedWithoutPublication()
    {
        var publications = 0;
        var fixture = new Fixture(publishRecording: (_, _) =>
        {
            Interlocked.Increment(ref publications);
            return Task.FromResult("content://gallery/recording");
        });
        var plan = fixture.Enqueue();
        fixture.Coordinator.ApprovePreflight(true, () => Task.FromResult(true),
            new(ReactionRecordingMode.VideoWithAudio, MicrophoneConsent: true));
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Failed, Error: "audio initialization failed"));
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Failed, Error: "audio initialization failed"));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        Assert.Equal(ReactionIndicatorState.Unavailable, fixture.Coordinator.Indicator);
        Assert.Equal(0, publications);
        Assert.True(fixture.Model.IsReadyForBoxing);
        fixture.Close();
    }

    [Fact]
    public async Task ReadyPreflightRequiresApprovalAndCurrentCameraPermission()
    {
        var permission = false;
        var checks = 0;
        var fixture = new Fixture(permissionCheck: () =>
        {
            checks++;
            return Task.FromResult(permission);
        });

        Assert.False(await fixture.Coordinator.VerifyReadyPreflightAsync());
        Assert.Equal(0, checks);
        fixture.Approve();
        Assert.False(await fixture.Coordinator.VerifyReadyPreflightAsync());
        permission = true;
        Assert.True(await fixture.Coordinator.VerifyReadyPreflightAsync());
        permission = false;
        Assert.False(await fixture.Coordinator.VerifyReadyPreflightAsync());
    }

    [Fact]
    public async Task CancelledPreparationCannotApproveADeferredReadyCheck()
    {
        var permission = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fixture = new Fixture(permissionCheck: () => permission.Task);
        fixture.Approve();
        var check = fixture.Coordinator.VerifyReadyPreflightAsync();
        fixture.Coordinator.EndPreparation();
        fixture.Approve();
        permission.SetResult(true);
        Assert.False(await check);
    }

    [Fact]
    public async Task UndeclaredConsentCannotApprovePreflightOrCheckPermission()
    {
        var fixture = new Fixture(permissionCheck: () =>
            throw new InvalidOperationException("Permission must not be checked."));
        Assert.Throws<ArgumentException>(() => fixture.Coordinator.ApprovePreflight(false, () => Task.FromResult(true)));
        Assert.False(await fixture.Coordinator.VerifyReadyPreflightAsync());
    }

    [Fact]
    public async Task WithdrawingDeclarationClearsPreviousApproval()
    {
        var fixture = new Fixture();
        fixture.Approve();
        Assert.Throws<ArgumentException>(() => fixture.Coordinator.ApprovePreflight(false, () => Task.FromResult(true)));
        Assert.False(await fixture.Coordinator.VerifyReadyPreflightAsync());
        fixture.Open();
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Never);
        fixture.Close();
    }

    [Fact]
    public async Task EnteringReadyModePreservesApprovedPreparation()
    {
        var fixture = new Fixture();
        fixture.Model.CancelReadyMode();
        fixture.Approve();
        var plan = fixture.Enqueue();
        fixture.Model.SetReadyForBoxingCommand.Execute(null);
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Close();
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
    }

    [Fact]
    public async Task UserCanStopRecordingWithoutStoppingPlaybackOrReenablingIt()
    {
        var published = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fixture = new Fixture(publishRecording: (_, path) =>
        {
            published.TrySetResult(path);
            return Task.FromResult("content://gallery/recording");
        });
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        Assert.True(fixture.Coordinator.CanStopRecording);
        fixture.Coordinator.StopByUser();
        Assert.False(fixture.Coordinator.CanStopRecording);
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
        Assert.Equal(plan.Path, await published.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        Assert.True(fixture.Model.IsReadyForBoxing);
        fixture.Close();
        fixture.Open();
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Once);
        fixture.Close();
    }

    [Fact]
    public async Task UserCanStopRecordingOnEndingScreenWithoutClosingExperience()
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Model.CurrentState = BoxState.Playing;
        Assert.True(fixture.Model.TryBeginEndingTransition(out var revision));
        Assert.True(fixture.Model.CompleteEndingTransition(revision));
        Assert.True(fixture.Coordinator.CanStopRecording);

        fixture.Coordinator.StopByUser();
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        Assert.Equal(BoxState.ShowingEnding, fixture.Model.CurrentState);
        Assert.True(fixture.Model.IsReadyForBoxing);
        fixture.Close();
    }

    [Fact]
    public async Task RecordingLifecycleIsLoggedForDiagnosis()
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Close();
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Hidden);

        Assert.True(fixture.Logged("Preparer declared recipient consent"));
        Assert.True(fixture.Logged("Accepted OPEN"));
        Assert.True(fixture.Logged("camera started"));
        Assert.True(fixture.Logged("camera stopped"));
        Assert.True(fixture.Logged("MP4 finalized"));
    }

    [Fact]
    public async Task GalleryPublicationDoesNotBlockCloseOrTheNextRecording()
    {
        var publishing = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fixture = new Fixture(publishRecording: (_, _) =>
        {
            started.TrySetResult();
            return publishing.Task;
        });
        var first = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await first.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        first.StartResult.SetResult(new(first.Id, ReactionRecordingStatus.Started, first.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Close();
        Assert.Equal(BoxState.Waiting, fixture.Model.CurrentState);
        await first.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        first.StopResult.SetResult(new(first.Id, ReactionRecordingStatus.Completed, first.Path));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);

        var second = fixture.Enqueue();
        fixture.Open();
        await second.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(publishing.Task.IsCompleted);
        second.StartResult.SetResult(new(second.Id, ReactionRecordingStatus.Started, second.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Close();
        await second.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        second.StopResult.SetResult(new(second.Id, ReactionRecordingStatus.Completed, second.Path));
        publishing.SetResult("content://gallery/recording");
    }

    [Fact]
    public async Task GalleryFailureIsReportedWithoutInterruptingReadyMode()
    {
        var reported = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fixture = new Fixture(
            publishRecording: (_, _) => Task.FromException<string>(new IOException("Storage unavailable")),
            reportGalleryFailure: () => reported.TrySetResult());
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Close();
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
        await reported.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);

        Assert.True(fixture.Logged("Reaction gallery publication failed"));
        Assert.Equal(BoxState.Waiting, fixture.Model.CurrentState);
        Assert.True(fixture.Model.IsReadyForBoxing);
    }

    [Fact]
    public async Task FailedFinalizationDoesNotPublishToGallery()
    {
        var calls = 0;
        var fixture = new Fixture(publishRecording: (_, _) =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult("content://gallery/recording");
        });
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Close();
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Failed, Error: "encoder error"));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void RecordingIsOffByDefaultAndDoesNotChangeOpenOrClose()
    {
        var fixture = new Fixture();
        fixture.Open();
        Assert.Equal(BoxState.Starting, fixture.Model.CurrentState);
        fixture.Close();
        Assert.Equal(BoxState.Waiting, fixture.Model.CurrentState);
        Assert.True(fixture.Model.IsReadyForBoxing);
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Never);
    }

    [Fact]
    public async Task AcceptedOpenRequestsOnceAndNaturalEndingKeepsRecording()
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        fixture.Open();
        Assert.Equal(ReactionIndicatorState.Pending, fixture.Coordinator.Indicator);
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Model.CurrentState = BoxState.Playing;
        Assert.True(fixture.Model.TryBeginEndingTransition(out var revision));
        Assert.True(fixture.Model.CompleteEndingTransition(revision));
        Assert.Equal(ReactionIndicatorState.Recording, fixture.Coordinator.Indicator);
        Assert.Equal(0, plan.StopCount);
        fixture.Close();
        Assert.Equal(BoxState.Waiting, fixture.Model.CurrentState);
        Assert.True(fixture.Model.IsReadyForBoxing);
        Assert.Equal(ReactionIndicatorState.Stopping, fixture.Coordinator.Indicator);
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        fixture.Close();
        Assert.Equal(1, plan.StopCount);
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Hidden);
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Once);
    }

    [Fact]
    public async Task CloseDuringStartupCancelsAndCleansUpLateStart()
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        fixture.Close();
        Assert.True(plan.Token.IsCancellationRequested);
        Assert.Equal(ReactionIndicatorState.Stopping, fixture.Coordinator.Indicator);
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(ReactionIndicatorState.Stopping, fixture.Coordinator.Indicator);
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
    }

    [Fact]
    public async Task ReopenDuringFinalizationPlaysWithoutQueuingAnotherRecording()
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Close();
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        fixture.Open();
        Assert.Equal(BoxState.Starting, fixture.Model.CurrentState);
        Assert.Equal(ReactionIndicatorState.Stopping, fixture.Coordinator.Indicator);
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        Assert.Equal(ReactionIndicatorState.Unavailable, fixture.Coordinator.Indicator);
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Once);
        fixture.Close();
    }

    [Theory]
    [InlineData("permission")]
    [InlineData("indicator")]
    [InlineData("no-consent")]
    public async Task MissingPreflightDoesNotInterruptPlayback(string missing)
    {
        var fixture = new Fixture(permission: missing != "permission");
        if (missing != "no-consent")
        {
            fixture.Approve(indicatorVisible: missing != "indicator");
        }
        fixture.Open();
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Never);
        Assert.NotEqual(ReactionIndicatorState.Recording, fixture.Coordinator.Indicator);
        fixture.Close();
    }

    [Theory]
    [InlineData(ReactionRecordingStatus.Busy)]
    [InlineData(ReactionRecordingStatus.Failed)]
    public async Task CameraStartupFailureDoesNotInterruptPlayback(ReactionRecordingStatus status)
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, status, Error: "camera unavailable"));
        if (status == ReactionRecordingStatus.Failed)
        {
            await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
            plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Failed, Error: "camera unavailable"));
        }
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        Assert.Equal(ReactionIndicatorState.Unavailable, fixture.Coordinator.Indicator);
        fixture.Close();
    }

    [Fact]
    public async Task StartupTimeoutStopsTheOwnedSessionWithoutBlockingVideo()
    {
        var fixture = new Fixture(startupTimeout: TimeSpan.FromMilliseconds(250));
        var plan = fixture.Enqueue();
        plan.CancelStartWithToken = true;
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(ReactionIndicatorState.Stopping, fixture.Coordinator.Indicator);
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Cancelled));
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        Assert.Equal(ReactionIndicatorState.Unavailable, fixture.Coordinator.Indicator);
        fixture.Close();
    }

    [Fact]
    public async Task CameraFailureAfterStartDoesNotResetThePlayer()
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Recorder.Raise(x => x.RecordingFailed += null, fixture.Recorder.Object,
            new ReactionRecordingOutcome(plan.Id, ReactionRecordingStatus.Failed, Error: "encoder error"));
        Assert.Equal(ReactionIndicatorState.Unavailable, fixture.Coordinator.Indicator);
        Assert.True(fixture.Logged("Reaction recording failed"));
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Failed, Error: "encoder error"));
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        Assert.True(fixture.Model.IsReadyForBoxing);
        fixture.Close();
    }

    [Fact]
    public async Task CancelledPreparationCannotRecordAgainWithoutNewConsent()
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Model.CancelReadyMode();
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        fixture.Model.SetReadyForBoxingCommand.Execute(null);
        fixture.Open();
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Once);
        fixture.Close();
    }

    [Fact]
    public async Task FailedFinalizationDoesNotPreventTheNextPlayback()
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Close();
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Failed, Error: "disk error"));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        fixture.Coordinator.EndPreparation();
        fixture.Open();
        await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        Assert.True(fixture.Model.IsReadyForBoxing);
        fixture.Close();
    }

    [Theory]
    [InlineData("disconnect", false)]
    [InlineData("background", false)]
    [InlineData("background", true)]
    [InlineData("user-exit", false)]
    [InlineData("playback-error", false)]
    public async Task CancellationBoundariesStopTheRecording(string reason, bool withAudio)
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        fixture.Coordinator.ApprovePreflight(true, () => Task.FromResult(true),
            withAudio ? new(ReactionRecordingMode.VideoWithAudio, MicrophoneConsent: true) : new());
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        switch (reason)
        {
            case "disconnect":
                fixture.Model.RefreshConnection();
                break;
            case "playback-error":
                fixture.Model.ReportPlaybackFailure("decoder");
                break;
            default:
                fixture.Model.CancelReadyMode();
                break;
        }
        Assert.Equal(ReactionIndicatorState.Stopping, fixture.Coordinator.Indicator);
        Assert.False(fixture.Model.IsReadyForBoxing);
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Failed, Error: "finalization failed"));
        Assert.Equal(BoxState.Waiting, fixture.Model.CurrentState);
    }

    [Fact]
    public async Task LateFailureFromOldSessionCannotChangeNewIndicator()
    {
        var fixture = new Fixture();
        var first = fixture.Enqueue();
        fixture.Approve();
        fixture.Open();
        await first.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        first.StartResult.SetResult(new(first.Id, ReactionRecordingStatus.Started, first.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Close();
        await first.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        first.StopResult.SetResult(new(first.Id, ReactionRecordingStatus.Completed, first.Path));
        var second = fixture.Enqueue();
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        fixture.Open();
        Assert.Equal(ReactionIndicatorState.Pending, fixture.Coordinator.Indicator);
        await second.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        second.StartResult.SetResult(new(second.Id, ReactionRecordingStatus.Started, second.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Recorder.Raise(x => x.RecordingFailed += null, fixture.Recorder.Object,
            new ReactionRecordingOutcome(first.Id, ReactionRecordingStatus.Failed, Error: "late callback"));
        Assert.Equal(ReactionIndicatorState.Recording, fixture.Coordinator.Indicator);
        Assert.NotEqual(first.Id, second.Id);
        Assert.NotEqual(first.Path, second.Path);
        fixture.Close();
        await second.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        second.StopResult.SetResult(new(second.Id, ReactionRecordingStatus.Completed, second.Path));
    }

    [Fact]
    public async Task PreviewFollowsTheOwnedOpeningAndIsRevokedImmediatelyOnClose()
    {
        var fixture = new Fixture();
        var preview = new CameraRecordingPreview();
        var first = fixture.Enqueue();
        fixture.Coordinator.ApprovePreflight(true, () => Task.FromResult(true),
            new(Preview: preview, PreviewConsent: true));

        fixture.Open();
        fixture.Open();
        await first.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(preview.IsArmed(first.Id));
        Assert.False(preview.IsRecordingActive);
        Assert.Same(preview, first.Options!.Preview);

        first.StartResult.SetResult(new(first.Id, ReactionRecordingStatus.Started, first.Path));
        preview.RecordingStarted(first.Id);
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        Assert.True(preview.IsRecordingActive);
        fixture.Close();
        Assert.False(preview.IsRecordingActive);
        Assert.False(preview.IsArmed(first.Id));
        preview.RecordingStarted(first.Id);
        Assert.False(preview.IsRecordingActive);
        await first.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));

        fixture.Open();
        Assert.Equal(BoxState.Starting, fixture.Model.CurrentState);
        first.StopResult.SetResult(new(first.Id, ReactionRecordingStatus.Completed, first.Path));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        fixture.Close();
        var second = fixture.Enqueue();
        fixture.Open();
        await second.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotEqual(first.Id, second.Id);
        Assert.True(preview.IsArmed(second.Id));
        preview.RecordingStopped(first.Id);
        Assert.True(preview.IsArmed(second.Id));
        fixture.Close();
        second.StartResult.SetResult(new(second.Id, ReactionRecordingStatus.Cancelled));
        await second.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        second.StopResult.SetResult(new(second.Id, ReactionRecordingStatus.Cancelled));
    }

    [Fact]
    public async Task PreviewContinuesThroughEndingAndManualStopPreventsRestart()
    {
        var fixture = new Fixture();
        var preview = new CameraRecordingPreview();
        var plan = fixture.Enqueue();
        fixture.Coordinator.ApprovePreflight(true, () => Task.FromResult(true),
            new(ReactionRecordingMode.VideoWithAudio, MicrophoneConsent: true,
                Preview: preview, PreviewConsent: true));
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        preview.RecordingStarted(plan.Id);
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);

        fixture.Model.CurrentState = BoxState.Playing;
        Assert.True(fixture.Model.TryBeginEndingTransition(out var revision));
        Assert.True(fixture.Model.CompleteEndingTransition(revision));
        Assert.True(preview.IsRecordingActive);
        fixture.Coordinator.StopByUser();
        Assert.False(preview.IsRecordingActive);
        Assert.Equal(BoxState.ShowingEnding, fixture.Model.CurrentState);
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        fixture.Close();
        fixture.Open();
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Once);
    }

    [Fact]
    public async Task PreviewSetupFailureFallsBackToRecordingWithoutPreview()
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        var preview = new Mock<IReactionRecordingPreview>();
        preview.Setup(x => x.Arm(It.IsAny<Guid>())).Throws<InvalidOperationException>();
        fixture.Coordinator.ApprovePreflight(true, () => Task.FromResult(true),
            new(Preview: preview.Object, PreviewConsent: true));

        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(plan.Options!.Preview);
        Assert.False(plan.Options.PreviewConsent);
        Assert.True(fixture.Logged("Reaction preview could not be prepared"));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);
        fixture.Close();
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Completed, plan.Path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreviewIsRevokedWhenRecordingFailsOrPreparationIsCancelled(bool recordingFailure)
    {
        var fixture = new Fixture();
        var plan = fixture.Enqueue();
        var preview = new CameraRecordingPreview();
        fixture.Coordinator.ApprovePreflight(true, () => Task.FromResult(true),
            new(Preview: preview, PreviewConsent: true));
        fixture.Open();
        await plan.StartCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StartResult.SetResult(new(plan.Id, ReactionRecordingStatus.Started, plan.Path));
        preview.RecordingStarted(plan.Id);
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Recording);

        if (recordingFailure)
        {
            fixture.Recorder.Raise(x => x.RecordingFailed += null, fixture.Recorder.Object,
                new ReactionRecordingOutcome(plan.Id, ReactionRecordingStatus.Failed, Error: "surface lost"));
            await WaitForAsync(() => fixture.Model.CurrentState == BoxState.Playing);
        }
        else
        {
            fixture.Model.CancelReadyMode();
        }

        Assert.False(preview.IsRecordingActive);
        preview.RecordingStarted(plan.Id);
        Assert.False(preview.IsRecordingActive);
        await plan.StopCalled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        plan.StopResult.SetResult(new(plan.Id, ReactionRecordingStatus.Failed, Error: "interrupted"));
        await WaitForAsync(() => !fixture.Coordinator.HasOutstandingSession);
        fixture.Close();
    }

    [Fact]
    public async Task PreviewIsDisarmedWhenPermissionFailsBeforeCameraStart()
    {
        var fixture = new Fixture(permission: false);
        var preview = new Mock<IReactionRecordingPreview>();
        Guid armedId = Guid.Empty;
        preview.Setup(x => x.Arm(It.IsAny<Guid>())).Callback<Guid>(id => armedId = id);
        fixture.Coordinator.ApprovePreflight(true, () => Task.FromResult(true),
            new(Preview: preview.Object, PreviewConsent: true));
        fixture.Open();
        await WaitForAsync(() => fixture.Coordinator.Indicator == ReactionIndicatorState.Unavailable);
        Assert.NotEqual(Guid.Empty, armedId);
        preview.Verify(x => x.RecordingStopped(armedId, null), Times.AtLeastOnce);
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Never);
        fixture.Close();
    }

    [Fact]
    public void UndeclaredConsentNeverArmsPreview()
    {
        var fixture = new Fixture();
        var preview = new Mock<IReactionRecordingPreview>();
        Assert.Throws<ArgumentException>(() => fixture.Coordinator.ApprovePreflight(false,
            () => Task.FromResult(true), new(Preview: preview.Object, PreviewConsent: true)));
        fixture.Open();
        preview.Verify(x => x.Arm(It.IsAny<Guid>()), Times.Never);
        fixture.Recorder.Verify(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()), Times.Never);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline)
            {
                throw new TimeoutException("Timed out waiting for recording state.");
            }
            await Task.Delay(10);
        }
    }

    private sealed class Fixture
    {
        private readonly ConcurrentQueue<Plan> _plans = new();
        private readonly ConcurrentDictionary<Guid, Plan> _active = new();

        public Mock<IReactionRecordingTestService> Recorder { get; } = new();
        public Mock<ILogger<ReactionRecordingCoordinator>> Logger { get; } = new();
        public ReactionRecordingCoordinator Coordinator { get; }
        public MainViewModel Model { get; }

        public Fixture(bool permission = true, TimeSpan? startupTimeout = null,
            Func<Task<bool>>? permissionCheck = null,
            Func<Guid, string, Task<string>>? publishRecording = null,
            Action? reportGalleryFailure = null,
            Func<Task<bool>>? microphonePermissionCheck = null)
        {
            Recorder.Setup(x => x.StartRecordingAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<ReactionRecordingOptions>()))
                .Returns((Guid id, string path, CancellationToken token, ReactionRecordingOptions options) =>
                {
                    if (!_plans.TryDequeue(out var plan))
                    {
                        throw new InvalidOperationException("Unexpected recording request.");
                    }
                    plan.Id = id;
                    plan.Path = path;
                    plan.Token = token;
                    plan.Options = options;
                    _active[id] = plan;
                    if (plan.CancelStartWithToken)
                    {
                        token.Register(() => plan.StartResult.TrySetResult(new(id, ReactionRecordingStatus.Cancelled)));
                    }
                    plan.StartCalled.TrySetResult();
                    return plan.StartResult.Task;
                });
            Recorder.Setup(x => x.StopRecordingAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .Returns((Guid id, CancellationToken _) =>
                {
                    var plan = _active[id];
                    Interlocked.Increment(ref plan.StopCount);
                    plan.StopCalled.TrySetResult();
                    return plan.StopResult.Task;
                });
            Coordinator = new(Recorder.Object, Logger.Object,
                action => action(), permissionCheck ?? (() => Task.FromResult(permission)),
                id => $"private-{id:N}.mp4", startupTimeout, publishRecording, reportGalleryFailure,
                microphonePermissionCheck ?? (() => Task.FromResult(true)));
            var themes = new ThemeManager(new ThemeRegistry(), Mock.Of<IPreferences>(), NullLogger<ThemeManager>.Instance);
            Model = new MainViewModel(Mock.Of<IBluetoothService>(), Mock.Of<IVideoCatalogService>(), themes,
                Coordinator, () => true)
            {
                SelectedVideo = new VideoOption("Gift", "gift.mp4"),
                IsConnected = true,
                IsSelectedVideoPrepared = true
            };
            Model.SetReadyForBoxingCommand.Execute(null);
        }

        public Plan Enqueue()
        {
            var plan = new Plan();
            _plans.Enqueue(plan);
            return plan;
        }
        public void Approve(bool indicatorVisible = true) => Coordinator.ApprovePreflight(true, () => Task.FromResult(indicatorVisible));
        public void Open() => Model.HandleBoxEvent(new BoxEventReceivedEventArgs(BoxEventType.BoxOpened, 1));
        public void Close() => Model.HandleBoxEvent(new BoxEventReceivedEventArgs(BoxEventType.BoxClosed, 2));
        public bool Logged(string text) => Logger.Invocations.Any(invocation =>
            invocation.Method.Name == nameof(ILogger.Log)
            && invocation.Arguments[2]?.ToString()?.Contains(text, StringComparison.Ordinal) == true);
    }

    private sealed class Plan
    {
        public Guid Id;
        public string Path = "";
        public CancellationToken Token;
        public ReactionRecordingOptions? Options;
        public int StopCount;
        public bool CancelStartWithToken;
        public TaskCompletionSource StartCalled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource StopCalled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<ReactionRecordingOutcome> StartResult { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<ReactionRecordingOutcome> StopResult { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
