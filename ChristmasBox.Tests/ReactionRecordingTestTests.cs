using ChristmasBox.Services;

namespace ChristmasBox.Tests;

public sealed class ReactionRecordingTestTests
{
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
}
