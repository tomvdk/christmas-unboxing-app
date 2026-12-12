using System.Text.Json;
using ChristmasBox.Models;

namespace ChristmasBox.Services;

public sealed class VideoCatalogService : IVideoCatalogService
{
    private const string CatalogFileName = "Videos.json";

    public async Task<IReadOnlyList<VideoOption>> LoadAsync()
    {
        await using var catalogStream = await FileSystem.OpenAppPackageFileAsync(CatalogFileName);
        var videos = await JsonSerializer.DeserializeAsync<List<VideoOption>>(
            catalogStream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (videos is null || videos.Count == 0)
        {
            throw new InvalidDataException("Videos.json bevat geen video's.");
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var video in videos)
        {
            if (string.IsNullOrWhiteSpace(video.Name) || !IsValidFileName(video.FileName))
            {
                throw new InvalidDataException(
                    $"Ongeldige video-invoer in Videos.json: '{video.Name}' / '{video.FileName}'.");
            }

            if (!names.Add(video.Name) || !fileNames.Add(video.FileName))
            {
                throw new InvalidDataException(
                    $"Video-namen en bestandsnamen moeten uniek zijn: '{video.Name}' / '{video.FileName}'.");
            }
        }

        return videos;
    }

    public async Task<string> CopyToAppDataAsync(VideoOption video)
    {
        if (!IsValidFileName(video.FileName))
        {
            throw new InvalidDataException($"Ongeldige videobestandsnaam: '{video.FileName}'.");
        }

        var videoPath = Path.Combine(FileSystem.AppDataDirectory, video.FileName);
        await using var source = await FileSystem.OpenAppPackageFileAsync(video.FileName);
        await using var destination = File.Create(videoPath);
        await source.CopyToAsync(destination);
        return videoPath;
    }

    private static bool IsValidFileName(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName)
        && string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal)
        && string.Equals(Path.GetExtension(fileName), ".mp4", StringComparison.OrdinalIgnoreCase);
}
