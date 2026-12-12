using ChristmasBox.Models;

namespace ChristmasBox.Services;

public interface IVideoCatalogService
{
    Task<IReadOnlyList<VideoOption>> LoadAsync();

    Task<string> CopyToAppDataAsync(VideoOption video);
}
