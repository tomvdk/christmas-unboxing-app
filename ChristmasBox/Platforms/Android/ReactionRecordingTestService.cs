#if ANDROID
using AndroidX.Camera.Core;
using AndroidX.Camera.Lifecycle;
using AndroidX.Camera.Video;
using AndroidX.Core.Content;
using Java.IO;
using Java.Util.Concurrent;

namespace ChristmasBox.Services;

public sealed class ReactionRecordingTestService : IReactionRecordingTestService
{
    private readonly AndroidX.Activity.ComponentActivity _activity;
    private ProcessCameraProvider? _cameraProvider;
    private VideoCapture? _videoCapture;
    private Recorder? _recorder;
    private Recording? _recording;
    private TaskCompletionSource<string>? _finalization;

    public ReactionRecordingTestService()
    {
        _activity = (AndroidX.Activity.ComponentActivity)Platform.CurrentActivity!;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_cameraProvider is not null)
        {
            return;
        }

        var providerFuture = ProcessCameraProvider.GetInstance(_activity);
        _cameraProvider = await Task.Run(
            () => (ProcessCameraProvider?)providerFuture.Get(),
            cancellationToken);
        if (_cameraProvider is null)
        {
            throw new InvalidOperationException("CameraX kon geen camera-provider leveren.");
        }

        _recorder = new Recorder.Builder()
            .SetQualitySelector(QualitySelector.From(Quality.Hd!))
            .Build();
        _videoCapture = VideoCapture.WithOutput(_recorder);

        _cameraProvider.UnbindAll();
        _cameraProvider.BindToLifecycle(_activity, CameraSelector.DefaultFrontCamera, _videoCapture);
    }

    public async Task<string> StartRecordingAsync(CancellationToken cancellationToken = default)
    {
        if (_recording is not null)
        {
            throw new InvalidOperationException("Er loopt al een opname.");
        }
        await InitializeAsync(cancellationToken);
        if (_recorder is null)
        {
            throw new InvalidOperationException("De camera-opname is niet geinitialiseerd.");
        }

        var directory = Path.Combine(FileSystem.AppDataDirectory, "reactions", "poc");
        Directory.CreateDirectory(directory);
        var path = ReactionRecordingTestNaming.CreateRecordingPath(
            FileSystem.AppDataDirectory,
            DateTimeOffset.UtcNow);
        var file = new Java.IO.File(path);

        var finalization = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _finalization = finalization;
        var listener = new RecordingListener(
            () => finalization.TrySetResult(path),
            error => finalization.TrySetException(new InvalidOperationException(error)));

        var output = new FileOutputOptions.Builder(file).Build();
        var pending = _recorder.PrepareRecording(_activity, output);
        var executor = ContextCompat.GetMainExecutor(_activity)
            ?? throw new InvalidOperationException("De Android-uitvoeringsqueue is niet beschikbaar.");
        _recording = pending.Start(
            executor,
            listener);

        return path;
    }

    public async Task<string> StopRecordingAsync(CancellationToken cancellationToken = default)
    {
        if (_recording is null)
        {
            throw new InvalidOperationException("Er loopt geen opname.");
        }

        var finalization = _finalization
            ?? throw new InvalidOperationException("De opname heeft geen geldige finalisatietoestand.");
        _recording.Stop();
        _recording = null;
        using var registration = cancellationToken.Register(() => finalization.TrySetCanceled(cancellationToken));
        return await finalization.Task.WaitAsync(cancellationToken);
    }

    public Task CancelRecordingAsync()
    {
        if (_recording is null)
        {
            return Task.CompletedTask;
        }
        _recording.Stop();
        _recording = null;
        _finalization?.TrySetCanceled();
        _finalization = null;
        return Task.CompletedTask;
    }

    private sealed class RecordingListener : Java.Lang.Object, AndroidX.Core.Util.IConsumer
    {
        private readonly Action _completed;
        private readonly Action<string> _failed;

        public RecordingListener(Action completed, Action<string> failed)
        {
            _completed = completed;
            _failed = failed;
        }

        public void Accept(Java.Lang.Object? value)
        {
            var evt = value as VideoRecordEvent;
            if (evt is null)
            {
                return;
            }
            if (evt is VideoRecordEvent.Finalize finalize)
            {
                if (finalize.Error == 0)
                {
                    _completed();
                }
                else
                {
                    _failed($"CameraX-opname mislukt (foutcode {finalize.Error}).");
                }
            }
            else if (evt is VideoRecordEvent.Start)
            {
                // Start is complete; the caller owns UI state.
            }
        }
    }
}
#else
namespace ChristmasBox.Services;

public sealed class ReactionRecordingTestService : IReactionRecordingTestService
{
    public Task InitializeAsync(CancellationToken cancellationToken = default) =>
        Task.FromException(new PlatformNotSupportedException("CameraX is alleen beschikbaar op Android."));

    public Task<string> StartRecordingAsync(CancellationToken cancellationToken = default) =>
        Task.FromException<string>(new PlatformNotSupportedException("CameraX is alleen beschikbaar op Android."));

    public Task<string> StopRecordingAsync(CancellationToken cancellationToken = default) =>
        Task.FromException<string>(new PlatformNotSupportedException("CameraX is alleen beschikbaar op Android."));

    public Task CancelRecordingAsync() => Task.CompletedTask;
}
#endif
