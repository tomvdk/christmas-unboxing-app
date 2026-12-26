using System.Text.Json;
using System.Diagnostics;
using ChristmasBox.Models;

namespace ChristmasBox.Services;

public sealed class ImportedVideoStore
{
    private const long MaxVideoBytes = 250_000_000;
    private const long StorageReserve = 10 * 1024 * 1024;
    private readonly string _directory;
    private readonly Func<string, CancellationToken, Task> _validateVideo;
    private readonly Func<long> _availableBytes;
    private readonly SemaphoreSlim _operationLock = new(1, 1);
    private string CatalogPath => Path.Combine(_directory, "videos.json");

    public ImportedVideoStore(
        string directory,
        Func<string, CancellationToken, Task> validateVideo,
        Func<long> availableBytes)
    {
        _directory = directory;
        _validateVideo = validateVideo;
        _availableBytes = availableBytes;
    }

    public async Task<IReadOnlyList<VideoOption>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            var videos = await ReadCatalogAsync(cancellationToken);
            RecoverInterruptedOperations(videos);
            foreach (var video in videos)
            {
                if (!File.Exists(GetPath(video)))
                {
                    throw new FileNotFoundException($"Geïmporteerde video ontbreekt: {video.Name}", GetPath(video));
                }
            }
            return videos;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task<VideoOption> ImportAsync(
        Stream source,
        string name,
        IEnumerable<string> reservedNames,
        IProgress<VideoImportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        await _operationLock.WaitAsync(cancellationToken);
        string? temporaryPath = null;
        string? videoPath = null;
        var committed = false;
        try
        {
            var videos = await ReadCatalogAsync(cancellationToken);
            name = ValidateName(name, videos.Select(video => video.Name).Concat(reservedNames));
            Directory.CreateDirectory(_directory);
            long? total = source.CanSeek ? source.Length - source.Position : null;
            if (total > MaxVideoBytes)
            {
                throw new InvalidDataException("Een video mag maximaal 250 MB groot zijn.");
            }
            var budget = _availableBytes() - StorageReserve;
            if (budget <= 0 || total is { } length && length > budget)
            {
                throw new IOException("Onvoldoende vrije opslag om deze video te importeren. Maak ruimte vrij.");
            }

            var video = new VideoOption(name, $"{Guid.NewGuid():N}.mp4", true);
            videoPath = GetPath(video);
            temporaryPath = videoPath + ".importing";
            long copied = 0;
            var progressTimer = Stopwatch.StartNew();
            await using (var destination = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    if (copied + read > MaxVideoBytes)
                    {
                        throw new InvalidDataException("Een video mag maximaal 250 MB groot zijn.");
                    }
                    if (copied + read > budget)
                    {
                        throw new IOException("Onvoldoende vrije opslag om deze video te importeren. Maak ruimte vrij.");
                    }
                    await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    copied += read;
                    if (progressTimer.ElapsedMilliseconds >= 100)
                    {
                        progress?.Report(new VideoImportProgress(copied, total));
                        progressTimer.Restart();
                    }
                }
                await destination.FlushAsync(cancellationToken);
            }
            if (copied == 0)
            {
                throw new InvalidDataException("Het gekozen videobestand is leeg.");
            }
            progress?.Report(new VideoImportProgress(copied, total, true));
            await _validateVideo(temporaryPath, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, videoPath);
            videos.Add(video);
            await SaveCatalogAsync(videos, cancellationToken);
            committed = true;
            return video;
        }
        finally
        {
            try
            {
                if (temporaryPath is not null && File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
                if (!committed && videoPath is not null && File.Exists(videoPath))
                {
                    File.Delete(videoPath);
                }
            }
            finally
            {
                _operationLock.Release();
            }
        }
    }

    public async Task<VideoOption> RenameAsync(VideoOption video, string name, IEnumerable<string> reservedNames)
    {
        await _operationLock.WaitAsync();
        try
        {
            var videos = await ReadCatalogAsync(CancellationToken.None);
            var index = FindImportedVideo(videos, video);
            name = ValidateName(name, videos.Where(item => item.FileName != video.FileName)
                .Select(item => item.Name).Concat(reservedNames));
            var renamed = videos[index] with { Name = name };
            videos[index] = renamed;
            await SaveCatalogAsync(videos, CancellationToken.None);
            return renamed;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task DeleteAsync(VideoOption video)
    {
        await _operationLock.WaitAsync();
        try
        {
            var videos = await ReadCatalogAsync(CancellationToken.None);
            var index = FindImportedVideo(videos, video);
            var path = GetPath(videos[index]);
            var deletingPath = path + ".deleting";
            File.Move(path, deletingPath);
            try
            {
                videos.RemoveAt(index);
                await SaveCatalogAsync(videos, CancellationToken.None);
            }
            catch
            {
                File.Move(deletingPath, path);
                throw;
            }
            File.Delete(deletingPath);
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public string GetPath(VideoOption video)
    {
        if (!video.IsImported || !IsSafeFileName(video.FileName))
        {
            throw new InvalidDataException("Ongeldig geïmporteerd videobestand.");
        }
        return Path.Combine(_directory, video.FileName);
    }

    private async Task<List<VideoOption>> ReadCatalogAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(CatalogPath))
        {
            return new List<VideoOption>();
        }
        await using var stream = File.OpenRead(CatalogPath);
        var videos = await JsonSerializer.DeserializeAsync<List<VideoOption>>(stream, cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("Het lokale videoregister is ongeldig.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var video in videos)
        {
            if (video is null || !video.IsImported || !IsSafeFileName(video.FileName)
                || string.IsNullOrWhiteSpace(video.Name) || !names.Add(video.Name) || !files.Add(video.FileName))
            {
                throw new InvalidDataException("Het lokale videoregister bevat ongeldige of dubbele video's.");
            }
        }
        return videos;
    }

    private async Task SaveCatalogAsync(List<VideoOption> videos, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_directory);
        var temporary = CatalogPath + ".tmp";
        try
        {
            await using (var stream = File.Create(temporary))
            {
                await JsonSerializer.SerializeAsync(stream, videos, cancellationToken: cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, CatalogPath, true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private void RecoverInterruptedOperations(List<VideoOption> videos)
    {
        if (!Directory.Exists(_directory))
        {
            return;
        }
        var registered = videos.Select(video => video.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var deleting in Directory.EnumerateFiles(_directory, "*.mp4.deleting"))
        {
            var original = deleting[..^".deleting".Length];
            if (registered.Contains(Path.GetFileName(original)))
            {
                File.Move(deleting, original);
            }
            else
            {
                File.Delete(deleting);
            }
        }
        foreach (var temporary in Directory.EnumerateFiles(_directory, "*.mp4.importing"))
        {
            File.Delete(temporary);
        }
        foreach (var file in Directory.EnumerateFiles(_directory, "*.mp4"))
        {
            if (!registered.Contains(Path.GetFileName(file)))
            {
                File.Delete(file);
            }
        }
    }

    private static int FindImportedVideo(List<VideoOption> videos, VideoOption video)
    {
        var index = video.IsImported ? videos.FindIndex(item => item.FileName == video.FileName) : -1;
        return index >= 0 ? index : throw new InvalidOperationException("Alleen bestaande eigen video's kunnen worden gewijzigd.");
    }

    private static string ValidateName(string name, IEnumerable<string> existingNames)
    {
        name = name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidDataException("Geef de video een naam.");
        }
        if (existingNames.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Er bestaat al een video met deze naam. Kies een andere naam.");
        }
        return name;
    }

    private static bool IsSafeFileName(string? fileName) =>
        fileName is not null && fileName.Length == 36 && fileName.EndsWith(".mp4", StringComparison.Ordinal)
        && Guid.TryParseExact(fileName[..32], "N", out _);
}
