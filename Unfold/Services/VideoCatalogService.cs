using System.Text.Json;
using System.Globalization;
using ChristmasBox.Models;
using Microsoft.Maui.Storage;

namespace ChristmasBox.Services;

public sealed class VideoCatalogService : IVideoCatalogService
{
    private const string CatalogFileName = "Videos.json";
    private readonly Func<Task<Stream>> _openCatalog;
    private readonly ImportedVideoStore _importedVideos;

    public VideoCatalogService() : this(
        () => FileSystem.OpenAppPackageFileAsync(CatalogFileName),
        new ImportedVideoStore(
            Path.Combine(FileSystem.AppDataDirectory, "imported-videos"),
            ValidateVideoAsync,
            GetAvailableBytes))
    {
    }

    internal VideoCatalogService(Func<Task<Stream>> openCatalog, ImportedVideoStore importedVideos)
    {
        _openCatalog = openCatalog;
        _importedVideos = importedVideos;
    }

    public async Task<IReadOnlyList<VideoOption>> LoadAsync()
    {
        await using var catalogStream = await _openCatalog();
        var videos = await JsonSerializer.DeserializeAsync<List<VideoOption>>(
            catalogStream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (videos is null)
        {
            throw new InvalidDataException("Videos.json bevat geen geldige videolijst.");
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var video in videos)
        {
            if (video is null || video.IsImported || string.IsNullOrWhiteSpace(video.Name) || !IsValidFileName(video.FileName))
            {
                throw new InvalidDataException("Videos.json bevat een ongeldige video-invoer.");
            }

            if (!names.Add(video.Name) || !fileNames.Add(video.FileName))
            {
                throw new InvalidDataException(
                    $"Video-namen en bestandsnamen moeten uniek zijn: '{video.Name}' / '{video.FileName}'.");
            }
        }

        var imported = await _importedVideos.LoadAsync();
        foreach (var video in imported)
        {
            if (!names.Add(video.Name))
            {
                throw new InvalidDataException($"De naam '{video.Name}' staat zowel in de meegeleverde als eigen video's.");
            }
            videos.Add(video);
        }
        return videos;
    }

    public async Task<string> CopyToAppDataAsync(VideoOption video)
    {
        if (video.IsImported)
        {
            var importedPath = _importedVideos.GetPath(video);
            if (!File.Exists(importedPath))
            {
                throw new FileNotFoundException($"Eigen video ontbreekt: {video.Name}", importedPath);
            }
            return importedPath;
        }
        if (!IsValidFileName(video.FileName))
        {
            throw new InvalidDataException($"Ongeldige videobestandsnaam: '{video.FileName}'.");
        }

        var directory = Path.Combine(FileSystem.AppDataDirectory, "packaged-videos");
        Directory.CreateDirectory(directory);
        var videoPath = Path.Combine(directory, video.FileName);
        await using var source = await FileSystem.OpenAppPackageFileAsync(video.FileName);
        await using var destination = File.Create(videoPath);
        await source.CopyToAsync(destination);
        return videoPath;
    }

    public async Task<VideoOption> ImportAsync(Stream source, string name, IProgress<VideoImportProgress> progress, CancellationToken cancellationToken)
    {
        var videos = await LoadAsync();
        return await _importedVideos.ImportAsync(source, name, videos.Where(video => !video.IsImported).Select(video => video.Name), progress, cancellationToken);
    }

    public async Task<VideoOption> RenameAsync(VideoOption video, string name)
    {
        var videos = await LoadAsync();
        return await _importedVideos.RenameAsync(video, name, videos.Where(item => !item.IsImported).Select(item => item.Name));
    }

    public Task DeleteAsync(VideoOption video) => _importedVideos.DeleteAsync(video);

    internal static PlaybackOrientation? DetermineOrientation(int width, int height, int rotation)
    {
        if (width <= 0 || height <= 0 || rotation is not (0 or 90 or 180 or 270))
        {
            throw new InvalidDataException("De beeldafmetingen of rotatie van de video zijn ongeldig.");
        }
        if (rotation is 90 or 270)
        {
            (width, height) = (height, width);
        }
        return width == height ? null
            : width > height ? PlaybackOrientation.Landscape : PlaybackOrientation.Portrait;
    }

#if ANDROID
    public Task<PlaybackOrientation?> GetOrientationAsync(string videoPath) => Task.Run(() =>
    {
        using var metadata = new Android.Media.MediaMetadataRetriever();
        metadata.SetDataSource(videoPath);
        if (!int.TryParse(metadata.ExtractMetadata(Android.Media.MetadataKey.VideoWidth),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var width)
            || !int.TryParse(metadata.ExtractMetadata(Android.Media.MetadataKey.VideoHeight),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var height)
            || !int.TryParse(metadata.ExtractMetadata(Android.Media.MetadataKey.VideoRotation),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var rotation))
        {
            throw new InvalidDataException("De beeldafmetingen of rotatie van de video zijn niet beschikbaar.");
        }
        return DetermineOrientation(width, height, rotation);
    });
#else
    public Task<PlaybackOrientation?> GetOrientationAsync(string videoPath) =>
        Task.FromException<PlaybackOrientation?>(
            new PlatformNotSupportedException("Video-oriëntatie herkennen is alleen beschikbaar op Android."));
#endif

    private static long GetAvailableBytes()
    {
#if ANDROID
        using var storage = new Android.OS.StatFs(FileSystem.AppDataDirectory);
        return storage.AvailableBytes;
#else
        return new DriveInfo(Path.GetPathRoot(FileSystem.AppDataDirectory)!).AvailableFreeSpace;
#endif
    }

    private static Task ValidateVideoAsync(string path, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
#if ANDROID
            using var player = new Android.Media.MediaPlayer();
            try
            {
                player.SetDataSource(path);
                player.Prepare();
                if (player.VideoWidth <= 0 || player.VideoHeight <= 0 || player.Duration <= 0)
                {
                    throw new InvalidDataException("Dit bestand bevat geen bruikbare video.");
                }
            }
            finally
            {
                player.Release();
            }
            cancellationToken.ThrowIfCancellationRequested();
#else
            throw new PlatformNotSupportedException("Video-import is alleen beschikbaar op Android.");
#endif
        }, cancellationToken);

    private static bool IsValidFileName(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName)
        && string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal)
        && string.Equals(Path.GetExtension(fileName), ".mp4", StringComparison.OrdinalIgnoreCase);
}
