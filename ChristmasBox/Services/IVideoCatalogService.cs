using ChristmasBox.Models;

namespace ChristmasBox.Services;

public interface IVideoCatalogService
{
    Task<IReadOnlyList<VideoOption>> LoadAsync();

    Task<string> CopyToAppDataAsync(VideoOption video);

    Task<PlaybackOrientation?> GetOrientationAsync(string videoPath);

    Task<VideoOption> ImportAsync(Stream source, string name, IProgress<VideoImportProgress> progress, CancellationToken cancellationToken);

    Task<VideoOption> RenameAsync(VideoOption video, string name);

    Task DeleteAsync(VideoOption video);
}
