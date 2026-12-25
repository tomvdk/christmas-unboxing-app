namespace ChristmasBox.Services;

internal sealed class ReactionRecordingSignals
{
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<string> _finalized = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task Started => _started.Task;
    public Task<string> Finalized => _finalized.Task;
    public bool HasStarted => _started.Task.IsCompletedSuccessfully;

    public void OnStarted() => _started.TrySetResult();

    public void OnFinalized(string path, Exception? error)
    {
        if (error is null && HasStarted)
        {
            _finalized.TrySetResult(path);
            return;
        }

        error ??= new InvalidOperationException("De opname is gestopt voordat deze begon.");
        _started.TrySetException(error);
        _finalized.TrySetException(error);
    }
}
