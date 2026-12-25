using ChristmasBox.Services;

namespace ChristmasBox.Tests;

public sealed class ReactionRecordingTestTests
{
    [Fact]
    public async Task RecordingStartIsConfirmedBeforeCompletion()
    {
        var signals = new ReactionRecordingSignals();
        Assert.False(signals.Started.IsCompleted);
        signals.OnStarted();
        await signals.Started;
        Assert.False(signals.Finalized.IsCompleted);
        signals.OnFinalized("reaction.mp4", null);
        Assert.Equal("reaction.mp4", await signals.Finalized);
    }

    [Fact]
    public async Task RecordingFailureBeforeStartFailsBothOperations()
    {
        var signals = new ReactionRecordingSignals();
        var failure = new InvalidOperationException("camera failed");
        signals.OnFinalized("reaction.mp4", failure);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => signals.Started));
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => signals.Finalized));
    }

    [Fact]
    public async Task RecordingFailureAfterStartFailsFinalization()
    {
        var signals = new ReactionRecordingSignals();
        signals.OnStarted();
        var failure = new InvalidOperationException("camera disconnected");
        signals.OnFinalized("reaction.mp4", failure);
        await signals.Started;
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => signals.Finalized));
    }

    [Fact]
    public async Task FinalizationBeforeStartIsNotReportedAsSuccess()
    {
        var signals = new ReactionRecordingSignals();
        signals.OnFinalized("reaction.mp4", null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => signals.Started);
        await Assert.ThrowsAsync<InvalidOperationException>(() => signals.Finalized);
    }

    [Fact]
    public async Task CancelledStartWaitDoesNotCancelFinalization()
    {
        var signals = new ReactionRecordingSignals();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => signals.Started.WaitAsync(cancellation.Token));
        signals.OnStarted();
        signals.OnFinalized("reaction.mp4", null);
        Assert.Equal("reaction.mp4", await signals.Finalized);
    }

    [Fact]
    public void LatestRecordingUsesMostRecentRecordingName()
    {
        var root = Path.Combine(Path.GetTempPath(), $"unfold-poc-{Guid.NewGuid():N}");
        try
        {
            Assert.Null(ReactionRecordingTestNaming.FindLatestRecording(root));
            var first = ReactionRecordingTestNaming.CreateRecordingPath(root, DateTimeOffset.UtcNow);
            var second = ReactionRecordingTestNaming.CreateRecordingPath(root, DateTimeOffset.UtcNow.AddSeconds(1));
            Directory.CreateDirectory(Path.GetDirectoryName(first)!);
            File.WriteAllText(second, "newer");
            File.WriteAllText(first, "older");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(first)!, "unrelated.mp4"), "ignored");

            Assert.Equal(second, ReactionRecordingTestNaming.FindLatestRecording(root));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void RecordingPathUsesPrivatePocDirectoryAndUniqueTimestamp()
    {
        var first = ReactionRecordingTestNaming.CreateRecordingPath(
            @"C:\Users\test\AppData",
            new DateTimeOffset(2026, 12, 24, 11, 49, 41, TimeSpan.FromHours(1))
                .AddMilliseconds(123));

        var second = ReactionRecordingTestNaming.CreateRecordingPath(
            @"C:\Users\test\AppData",
            new DateTimeOffset(2026, 12, 24, 11, 49, 41, TimeSpan.FromHours(1))
                .AddMilliseconds(124));

        Assert.Contains(Path.Combine("reactions", "poc"), first);
        Assert.EndsWith(".mp4", first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void RecordingPathRejectsMissingAppDataDirectory()
    {
        Assert.Throws<ArgumentException>(() =>
            ReactionRecordingTestNaming.CreateRecordingPath("", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RecordingPathsAreUniqueEvenAtTheSameTimestamp()
    {
        var timestamp = DateTimeOffset.UtcNow;
        var first = ReactionRecordingTestNaming.CreateRecordingPath("private", timestamp);
        var second = ReactionRecordingTestNaming.CreateRecordingPath("private", timestamp);

        Assert.NotEqual(first, second);
    }
}
