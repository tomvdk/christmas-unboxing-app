using ChristmasBox.Services;

namespace ChristmasBox.Controls;

public sealed class CameraRecordingPreview : View, IReactionRecordingPreview
{
    private Guid? _sessionId;

    public event EventHandler? StateChanged;
    public event Action<Guid>? SurfaceLost;
    public event Action<Guid>? SurfaceRevoked;
    public bool IsRecordingActive { get; private set; }
    public string? Error { get; private set; }

    public void Arm(Guid sessionId)
    {
        _sessionId = sessionId;
        IsRecordingActive = false;
        Error = null;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool IsArmed(Guid sessionId) => _sessionId == sessionId;

    public void RecordingStarted(Guid sessionId)
    {
        if (!IsArmed(sessionId))
        {
            return;
        }
        IsRecordingActive = true;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RecordingStopped(Guid sessionId, string? error = null)
    {
        if (!IsArmed(sessionId))
        {
            return;
        }
        _sessionId = null;
        IsRecordingActive = false;
        Error = error;
        SurfaceRevoked?.Invoke(sessionId);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void OnSurfaceLost()
    {
        if (_sessionId is not { } sessionId || !IsRecordingActive)
        {
            return;
        }
        RecordingStopped(sessionId, "Het cameravoorbeeld is onderbroken.");
        SurfaceLost?.Invoke(sessionId);
    }
}
