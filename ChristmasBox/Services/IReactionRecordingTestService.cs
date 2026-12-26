namespace ChristmasBox.Services;

public enum ReactionRecordingMode
{
    VideoOnly,
    VideoWithAudio
}

public interface IReactionRecordingPreview
{
    void Arm(Guid sessionId);
    void RecordingStopped(Guid sessionId, string? error = null);
}

public sealed record ReactionRecordingOptions(
    ReactionRecordingMode Mode = ReactionRecordingMode.VideoOnly,
    bool MicrophoneConsent = false,
    IReactionRecordingPreview? Preview = null,
    bool PreviewConsent = false)
{
    public string? ValidationError => Preview is not null && !PreviewConsent
        ? "Toestemming voor het cameravoorbeeld is vereist."
        : Mode switch
    {
        ReactionRecordingMode.VideoOnly => null,
        ReactionRecordingMode.VideoWithAudio when MicrophoneConsent => null,
        ReactionRecordingMode.VideoWithAudio => "Toestemming voor microfoonopname is vereist.",
        _ => "De opnamemodus is ongeldig."
    };
}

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
        Guid sessionId, string outputPath, CancellationToken cancellationToken = default,
        ReactionRecordingOptions? options = null);
    Task<ReactionRecordingOutcome> StopRecordingAsync(
        Guid sessionId, CancellationToken cancellationToken = default);
}
