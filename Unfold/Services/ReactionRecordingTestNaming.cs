namespace ChristmasBox.Services;

public static class ReactionRecordingTestNaming
{
    public static string? FindLatestRecording(string appDataDirectory)
    {
        var directory = Path.Combine(appDataDirectory, "reactions", "poc");
        return Directory.Exists(directory)
            ? Directory.EnumerateFiles(directory, "reaction-*.mp4")
                .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
                .FirstOrDefault()
            : null;
    }

    public static string CreateRecordingPath(string appDataDirectory, DateTimeOffset timestamp)
    {
        if (string.IsNullOrWhiteSpace(appDataDirectory))
        {
            throw new ArgumentException("App-data-map is vereist.", nameof(appDataDirectory));
        }

        var directory = Path.Combine(appDataDirectory, "reactions", "poc");
        return Path.Combine(
            directory,
            $"reaction-{timestamp.UtcDateTime:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.mp4");
    }
}
