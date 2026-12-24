namespace ChristmasBox.Services;

public interface IReactionRecordingTestService
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<string> StartRecordingAsync(CancellationToken cancellationToken = default);
    Task<string> StopRecordingAsync(CancellationToken cancellationToken = default);
    Task CancelRecordingAsync();
}
