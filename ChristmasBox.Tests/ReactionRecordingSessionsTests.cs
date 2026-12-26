using ChristmasBox.Services;
using ChristmasBox.Controls;

namespace ChristmasBox.Tests;

public sealed class ReactionRecordingSessionsTests
{
    [Fact]
    public async Task PreviewOptionsStayWithTheOwnedSession()
    {
        var camera = new FakeCamera();
        var sessions = new ReactionRecordingSessions(camera.RunAsync);
        var preview = new CameraRecordingPreview();
        var options = new ReactionRecordingOptions(Preview: preview, PreviewConsent: true);
        var session = Guid.NewGuid();
        var start = sessions.StartAsync(session, "first.mp4", options: options);
        Assert.Same(options, camera.Options);
        Assert.Equal(ReactionRecordingStatus.Busy,
            (await sessions.StartAsync(Guid.NewGuid(), "second.mp4")).Status);
        camera.Started();
        await start;
        var stop = sessions.StopAsync(session);
        camera.Complete(ReactionRecordingStatus.Completed);
        Assert.Equal(ReactionRecordingStatus.Completed, (await stop).Status);
    }

    [Fact]
    public async Task SequentialSessionsPassTheirOwnRecordingModeToNativeCamera()
    {
        var firstCamera = new FakeCamera();
        var secondCamera = new FakeCamera();
        var calls = 0;
        var sessions = new ReactionRecordingSessions((id, path, mode, started, stop) =>
            (++calls == 1 ? firstCamera : secondCamera).RunAsync(id, path, mode, started, stop));
        var audioId = Guid.NewGuid();
        var audioStart = sessions.StartAsync(audioId, "audio.mp4",
            options: new(ReactionRecordingMode.VideoWithAudio, MicrophoneConsent: true));
        Assert.Equal(ReactionRecordingMode.VideoWithAudio, firstCamera.Mode);
        firstCamera.Started();
        await audioStart;
        var audioStop = sessions.StopAsync(audioId);
        firstCamera.Complete(ReactionRecordingStatus.Completed);
        await audioStop;

        var videoId = Guid.NewGuid();
        var videoStart = sessions.StartAsync(videoId, "video.mp4");
        Assert.Equal(ReactionRecordingMode.VideoOnly, secondCamera.Mode);
        secondCamera.Started();
        await videoStart;
        var videoStop = sessions.StopAsync(videoId);
        secondCamera.Complete(ReactionRecordingStatus.Completed);
        await videoStop;
    }

    [Fact]
    public async Task StartAndDuplicateStopsShareFinalizationAndBlockOtherStarts()
    {
        var camera = new FakeCamera();
        var sessions = new ReactionRecordingSessions(camera.RunAsync);
        var id = Guid.NewGuid();
        var start = sessions.StartAsync(id, "first.mp4");
        Assert.False(start.IsCompleted);
        camera.Started();
        Assert.Equal(ReactionRecordingStatus.Started, (await start).Status);

        var stop1 = sessions.StopAsync(id);
        var stop2 = sessions.StopAsync(id);
        Assert.True(camera.StopRequested);
        Assert.False(stop1.IsCompleted);
        Assert.False(stop2.IsCompleted);
        Assert.Equal(ReactionRecordingStatus.Busy, (await sessions.StartAsync(Guid.NewGuid(), "other.mp4")).Status);
        camera.Complete(ReactionRecordingStatus.Completed);
        Assert.Equal(await stop1, await stop2);
        Assert.Equal("first.mp4", (await stop1).Path);
        Assert.Equal(await stop1, await sessions.StopAsync(id));
        Assert.Equal(1, camera.StopCount);
    }

    [Fact]
    public async Task CompetingAndDuplicateStartsAndWrongOwnerAreRejected()
    {
        var camera = new FakeCamera();
        var sessions = new ReactionRecordingSessions(camera.RunAsync);
        var id = Guid.NewGuid();
        var start = sessions.StartAsync(id, "first.mp4");
        var other = Guid.NewGuid();
        Assert.Equal(ReactionRecordingStatus.Busy, (await sessions.StartAsync(id, "first.mp4")).Status);
        Assert.Equal(ReactionRecordingStatus.Busy, (await sessions.StartAsync(other, "other.mp4")).Status);
        Assert.Equal(ReactionRecordingStatus.SessionMismatch, (await sessions.StopAsync(other)).Status);
        Assert.False(camera.StopRequested);
        camera.Started();
        await start;
        var stop = sessions.StopAsync(id);
        camera.Complete(ReactionRecordingStatus.Completed);
        await stop;
        Assert.Equal(ReactionRecordingStatus.SessionMismatch, (await sessions.StartAsync(id, "first.mp4")).Status);
    }

    [Fact]
    public async Task ConcurrentStartsReserveOnlyOneSession()
    {
        var launch = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var runCount = 0;
        var sessions = new ReactionRecordingSessions(async (id, path, mode, started, stop) =>
        {
            Interlocked.Increment(ref runCount);
            started();
            await finish.Task;
            return new(new(id, ReactionRecordingStatus.Completed, path), true);
        });
        var attempts = Enumerable.Range(0, 20).Select(_ => Task.Run(async () =>
        {
            await launch.Task;
            return await sessions.StartAsync(Guid.NewGuid(), "recording.mp4");
        })).ToArray();
        launch.SetResult();
        var outcomes = await Task.WhenAll(attempts);
        var winner = Assert.Single(outcomes, outcome => outcome.Status == ReactionRecordingStatus.Started);
        Assert.Equal(19, outcomes.Count(outcome => outcome.Status == ReactionRecordingStatus.Busy));
        Assert.Equal(1, runCount);
        var stop = sessions.StopAsync(winner.SessionId);
        finish.SetResult();
        Assert.Equal(ReactionRecordingStatus.Completed, (await stop).Status);
    }

    [Fact]
    public async Task InitializationErrorIsReturnedAndReleasesOwnership()
    {
        var firstCamera = new FakeCamera();
        var secondCamera = new FakeCamera();
        var calls = 0;
        var sessions = new ReactionRecordingSessions((id, path, mode, started, stop) =>
            (++calls == 1 ? firstCamera : secondCamera).RunAsync(id, path, mode, started, stop));
        var first = sessions.StartAsync(Guid.NewGuid(), "first.mp4");
        firstCamera.Complete(ReactionRecordingStatus.Failed, error: "permission revoked");
        Assert.Equal("permission revoked", (await first).Error);
        var secondId = Guid.NewGuid();
        var second = sessions.StartAsync(secondId, "second.mp4");
        secondCamera.Started();
        Assert.Equal(ReactionRecordingStatus.Started, (await second).Status);
        var stop = sessions.StopAsync(secondId);
        secondCamera.Complete(ReactionRecordingStatus.Completed);
        await stop;
    }

    [Fact]
    public async Task CancellationDuringInitializationDoesNotReleaseOwnership()
    {
        var camera = new FakeCamera();
        var sessions = new ReactionRecordingSessions(camera.RunAsync);
        var id = Guid.NewGuid();
        using var cancellation = new CancellationTokenSource();
        var start = sessions.StartAsync(id, "first.mp4", cancellation.Token);
        cancellation.Cancel();
        Assert.Equal(ReactionRecordingStatus.Cancelled, (await start).Status);
        Assert.True(camera.StopRequested);
        var stop = sessions.StopAsync(id);
        Assert.False(stop.IsCompleted);
        Assert.Equal(ReactionRecordingStatus.Busy, (await sessions.StartAsync(Guid.NewGuid(), "other.mp4")).Status);
        camera.Started();
        camera.Complete(ReactionRecordingStatus.Cancelled);
        Assert.Equal(ReactionRecordingStatus.Cancelled, (await stop).Status);
    }

    [Fact]
    public async Task StopDuringInitializationWaitsForCleanup()
    {
        var camera = new FakeCamera();
        var sessions = new ReactionRecordingSessions(camera.RunAsync);
        var id = Guid.NewGuid();
        var start = sessions.StartAsync(id, "first.mp4");
        var stop = sessions.StopAsync(id);
        Assert.True(camera.StopRequested);
        camera.Started();
        Assert.False(start.IsCompleted);
        Assert.False(stop.IsCompleted);
        camera.Complete(ReactionRecordingStatus.Cancelled);
        Assert.Equal(ReactionRecordingStatus.Cancelled, (await start).Status);
        Assert.Equal(ReactionRecordingStatus.Cancelled, (await stop).Status);
    }

    [Fact]
    public async Task FinalizationBeforeStartIsNotReportedAsStarted()
    {
        var camera = new FakeCamera();
        var sessions = new ReactionRecordingSessions(camera.RunAsync);
        var id = Guid.NewGuid();
        var start = sessions.StartAsync(id, "first.mp4");
        camera.Complete(ReactionRecordingStatus.Completed);
        Assert.Equal(ReactionRecordingStatus.Failed, (await start).Status);
        Assert.Equal(ReactionRecordingStatus.Completed, (await sessions.StopAsync(id)).Status);
    }

    [Fact]
    public async Task CancelledStopWaitDoesNotCancelFinalization()
    {
        var camera = new FakeCamera();
        var sessions = new ReactionRecordingSessions(camera.RunAsync);
        var id = Guid.NewGuid();
        var start = sessions.StartAsync(id, "first.mp4");
        camera.Started();
        await start;
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Equal(ReactionRecordingStatus.Cancelled, (await sessions.StopAsync(id, cancellation.Token)).Status);
        Assert.Equal(ReactionRecordingStatus.Busy, (await sessions.StartAsync(Guid.NewGuid(), "other.mp4")).Status);
        var joined = sessions.StopAsync(id);
        camera.Complete(ReactionRecordingStatus.Completed);
        Assert.Equal(ReactionRecordingStatus.Completed, (await joined).Status);
    }

    [Fact]
    public async Task LateCallbacksAndOldStopCannotAffectNewSession()
    {
        var firstCamera = new FakeCamera();
        var secondCamera = new FakeCamera();
        var calls = 0;
        var sessions = new ReactionRecordingSessions((id, path, mode, started, stop) =>
            (++calls == 1 ? firstCamera : secondCamera).RunAsync(id, path, mode, started, stop));
        var firstId = Guid.NewGuid();
        var firstStart = sessions.StartAsync(firstId, "first.mp4");
        firstCamera.Started();
        await firstStart;
        var firstStop = sessions.StopAsync(firstId);
        firstCamera.Complete(ReactionRecordingStatus.Completed);
        await firstStop;

        var secondId = Guid.NewGuid();
        var secondStart = sessions.StartAsync(secondId, "second.mp4");
        firstCamera.Started();
        firstCamera.Complete(ReactionRecordingStatus.Failed);
        Assert.False(secondStart.IsCompleted);
        Assert.Equal(ReactionRecordingStatus.Completed, (await sessions.StopAsync(firstId)).Status);
        Assert.False(secondCamera.StopRequested);
        secondCamera.Started();
        Assert.Equal(ReactionRecordingStatus.Started, (await secondStart).Status);
        var secondStop = sessions.StopAsync(secondId);
        secondCamera.Complete(ReactionRecordingStatus.Completed);
        Assert.Equal("second.mp4", (await secondStop).Path);
    }

    [Fact]
    public async Task NativeFailureAfterStartIsReportedAndAllowsNextSessionAfterCleanup()
    {
        var camera = new FakeCamera();
        var nextCamera = new FakeCamera();
        var calls = 0;
        var sessions = new ReactionRecordingSessions((id, path, mode, started, stop) =>
            (++calls == 1 ? camera : nextCamera).RunAsync(id, path, mode, started, stop));
        var notification = new TaskCompletionSource<ReactionRecordingOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        sessions.RecordingFailed += (_, outcome) => notification.TrySetResult(outcome);
        var id = Guid.NewGuid();
        var start = sessions.StartAsync(id, "first.mp4");
        camera.Started();
        await start;
        camera.Complete(ReactionRecordingStatus.Failed, error: "activity destroyed");
        Assert.Equal("activity destroyed", (await notification.Task).Error);
        Assert.Equal(ReactionRecordingStatus.Failed, (await sessions.StopAsync(id)).Status);
        var nextId = Guid.NewGuid();
        var next = sessions.StartAsync(nextId, "next.mp4");
        nextCamera.Started();
        Assert.Equal(ReactionRecordingStatus.Started, (await next).Status);
        var nextStop = sessions.StopAsync(nextId);
        nextCamera.Complete(ReactionRecordingStatus.Completed);
        await nextStop;
    }

    [Fact]
    public async Task FailedCleanupKeepsCameraReserved()
    {
        var camera = new FakeCamera();
        var sessions = new ReactionRecordingSessions(camera.RunAsync);
        var id = Guid.NewGuid();
        var start = sessions.StartAsync(id, "first.mp4");
        camera.Started();
        await start;
        var stop = sessions.StopAsync(id);
        camera.Complete(ReactionRecordingStatus.Failed, resourcesReleased: false, error: "cleanup failed");
        Assert.Equal(ReactionRecordingStatus.Failed, (await stop).Status);
        Assert.Equal(ReactionRecordingStatus.Busy, (await sessions.StartAsync(Guid.NewGuid(), "next.mp4")).Status);
    }

    [Fact]
    public async Task FinalizedRecordingRemainsBusyUntilCleanupFinishesOnce()
    {
        var nativeFinalized = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanupEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanupFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cleanupCount = 0;
        var sessions = new ReactionRecordingSessions(async (id, path, mode, started, stop) =>
        {
            started();
            await nativeFinalized.Task;
            Interlocked.Increment(ref cleanupCount);
            cleanupEntered.TrySetResult();
            await cleanupFinished.Task;
            return new(new(id, ReactionRecordingStatus.Completed, path), true);
        });
        var id = Guid.NewGuid();
        Assert.Equal(ReactionRecordingStatus.Started, (await sessions.StartAsync(id, "first.mp4")).Status);
        var stop1 = sessions.StopAsync(id);
        var stop2 = sessions.StopAsync(id);
        nativeFinalized.SetResult();
        await cleanupEntered.Task;
        Assert.Equal(ReactionRecordingStatus.Busy, (await sessions.StartAsync(Guid.NewGuid(), "next.mp4")).Status);
        Assert.False(stop1.IsCompleted);
        Assert.False(stop2.IsCompleted);
        cleanupFinished.SetResult();
        Assert.Equal(await stop1, await stop2);
        Assert.Equal(1, cleanupCount);
    }

    private sealed class FakeCamera
    {
        private readonly TaskCompletionSource<ReactionRecordingRunResult> _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Action? _started;
        private Guid _id;
        private string? _path;
        private int _stopCount;

        public bool StopRequested => _stopCount != 0;
        public int StopCount => _stopCount;
        public ReactionRecordingMode Mode { get; private set; }
        public ReactionRecordingOptions? Options { get; private set; }

        public Task<ReactionRecordingRunResult> RunAsync(Guid id, string path, ReactionRecordingOptions options, Action started, CancellationToken stop)
        {
            _id = id;
            _path = path;
            Mode = options.Mode;
            Options = options;
            _started = started;
            stop.Register(() => Interlocked.Increment(ref _stopCount));
            return _finished.Task;
        }

        public void Started() => _started!();

        public void Complete(ReactionRecordingStatus status, bool resourcesReleased = true, string? error = null) =>
            _finished.TrySetResult(new(new(_id, status, status == ReactionRecordingStatus.Completed ? _path : null, error), resourcesReleased));
    }
}
