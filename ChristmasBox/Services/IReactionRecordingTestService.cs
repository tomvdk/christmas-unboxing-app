namespace ChristmasBox.Services;

public enum ReactionRecordingStatus
{
    Started,
    Completed,
    Cancelled,
    Busy,
    SessionMismatch,
    Failed
}

public sealed record ReactionRecordingOutcome(
    Guid SessionId,
    ReactionRecordingStatus Status,
    string? Path = null,
    string? Error = null);

public interface IReactionRecordingTestService
{
    event EventHandler<ReactionRecordingOutcome>? RecordingFailed;
    Task<ReactionRecordingOutcome> StartRecordingAsync(
        Guid sessionId, string outputPath, CancellationToken cancellationToken = default);
    Task<ReactionRecordingOutcome> StopRecordingAsync(
        Guid sessionId, CancellationToken cancellationToken = default);
}
