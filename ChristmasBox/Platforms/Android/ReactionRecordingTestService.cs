#if ANDROID
using Android.App;
using AndroidX.Camera.Core;
using AndroidX.Camera.Lifecycle;
using AndroidX.Camera.Video;
using AndroidX.Core.Content;
using ChristmasBox.Controls;
using AndroidX.Camera.View;
using AndroidApplication = Android.App.Application;
using Bundle = Android.OS.Bundle;

namespace ChristmasBox.Services;

public sealed class ReactionRecordingTestService : IReactionRecordingTestService
{
    private readonly ReactionRecordingSessions _sessions;

    public event EventHandler<ReactionRecordingOutcome>? RecordingFailed;

    public ReactionRecordingTestService()
    {
        _sessions = new ReactionRecordingSessions(RunRecordingAsync);
        _sessions.RecordingFailed += (_, outcome) => RecordingFailed?.Invoke(this, outcome);
    }

    public Task<ReactionRecordingOutcome> StartRecordingAsync(
        Guid sessionId, string outputPath, CancellationToken cancellationToken = default,
        ReactionRecordingOptions? options = null)
    {
        try
        {
            options ??= new();
            if (options.ValidationError is { } validationError)
            {
                throw new ArgumentException(validationError);
            }
            if (!Path.IsPathFullyQualified(outputPath))
            {
                throw new ArgumentException("Een absoluut opnamepad is vereist.");
            }
            var fullPath = Path.GetFullPath(outputPath);
            var noBackupDirectory = AndroidApplication.Context.NoBackupFilesDir?.AbsolutePath;
            if ((!IsInsideDirectory(FileSystem.AppDataDirectory, fullPath)
                 && (noBackupDirectory is null || !IsInsideDirectory(noBackupDirectory, fullPath)))
                || !string.Equals(Path.GetExtension(fullPath), ".mp4", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("De opname moet een MP4 in de privé-appmap zijn.");
            }
            return _sessions.StartAsync(sessionId, fullPath, cancellationToken, options);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Task.FromResult(new ReactionRecordingOutcome(sessionId, ReactionRecordingStatus.Failed, Error: ex.Message));
        }
    }

    public Task<ReactionRecordingOutcome> StopRecordingAsync(
        Guid sessionId, CancellationToken cancellationToken = default) =>
        _sessions.StopAsync(sessionId, cancellationToken);

    private static bool IsInsideDirectory(string directory, string path)
    {
        var relative = Path.GetRelativePath(directory, path);
        return !Path.IsPathRooted(relative) && relative != ".."
            && !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
    }

    private static async Task<ReactionRecordingRunResult> RunRecordingAsync(
        Guid sessionId, string path, ReactionRecordingOptions options, Action started, CancellationToken stopToken)
    {
        ProcessCameraProvider? provider = null;
        VideoCapture? capture = null;
        Preview? preview = null;
        Recorder? recorder = null;
        Recording? recording = null;
        ActivityObserver? observer = null;
        AndroidX.Activity.ComponentActivity? activity = null;
        var application = (AndroidApplication)AndroidApplication.Context;
        var finalized = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var audioFailure = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var previewFailure = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var activityStopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var result = new ReactionRecordingOutcome(sessionId, ReactionRecordingStatus.Cancelled);
        var released = true;
        var mode = options.Mode;
        var previewTarget = options.Preview as CameraRecordingPreview;
        Action<Guid>? surfaceLost = null;
        Action<Guid>? surfaceRevoked = null;

        try
        {
            stopToken.ThrowIfCancellationRequested();
            if (options.Preview is not null && previewTarget is null)
            {
                throw new InvalidOperationException("Het cameravoorbeeld is niet beschikbaar.");
            }
            if (File.Exists(path))
            {
                throw new IOException("Het opnamebestand bestaat al.");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            var providerTask = Task.Run(() =>
                (ProcessCameraProvider?)ProcessCameraProvider.GetInstance(application).Get());
            try
            {
                provider = await providerTask.WaitAsync(stopToken)
                    ?? throw new InvalidOperationException("CameraX kon geen camera-provider leveren.");
            }
            catch (OperationCanceledException) when (stopToken.IsCancellationRequested)
            {
                _ = providerTask.ContinueWith(
                    task => System.Diagnostics.Debug.WriteLine(task.Exception),
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                throw;
            }

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                stopToken.ThrowIfCancellationRequested();
                activity = Platform.CurrentActivity as AndroidX.Activity.ComponentActivity;
                var startedState = AndroidX.Lifecycle.Lifecycle.State.Started
                    ?? throw new InvalidOperationException("De Android-activiteitstatus is niet beschikbaar.");
                if (activity is null || activity.IsFinishing || activity.IsDestroyed
                    || !activity.Lifecycle.CurrentState.IsAtLeast(startedState))
                {
                    throw new InvalidOperationException("Er is geen actieve Android-activiteit beschikbaar.");
                }
                if (mode == ReactionRecordingMode.VideoWithAudio
                    && (ContextCompat.CheckSelfPermission(activity, Android.Manifest.Permission.RecordAudio)
                        != Android.Content.PM.Permission.Granted
                        || activity.PackageManager?.HasSystemFeature(Android.Content.PM.PackageManager.FeatureMicrophone) != true))
                {
                    throw new InvalidOperationException("Microfoonpermissie of microfoon niet beschikbaar.");
                }

                observer = new ActivityObserver(activity, activityStopped);
                application.RegisterActivityLifecycleCallbacks(observer);
                recorder = new Recorder.Builder()
                    .SetQualitySelector(QualitySelector.From(Quality.Hd!))
                    .Build();
                capture = VideoCapture.WithOutput(recorder);
                if (previewTarget is not null)
                {
                    if (!previewTarget.IsArmed(sessionId))
                    {
                        throw new InvalidOperationException("Het cameravoorbeeld hoort niet bij deze sessie.");
                    }
                    surfaceLost = id =>
                    {
                        if (id == sessionId)
                        {
                            previewFailure.TrySetResult(new InvalidOperationException("Het cameravoorbeeld is onderbroken."));
                        }
                    };
                    previewTarget.SurfaceLost += surfaceLost;
                    surfaceRevoked = id =>
                    {
                        if (id != sessionId || preview is null)
                        {
                            return;
                        }
                        try
                        {
                            preview.SurfaceProvider = null;
                        }
                        catch (Exception ex) when (ex is Java.Lang.Exception or InvalidOperationException)
                        {
                            previewFailure.TrySetResult(ex);
                        }
                    };
                    previewTarget.SurfaceRevoked += surfaceRevoked;
                    preview = new Preview.Builder().Build();
                    try
                    {
                        provider.BindToLifecycle(activity, CameraSelector.DefaultFrontCamera, preview, capture);
                    }
                    catch (Exception ex) when (ex is Java.Lang.Exception or InvalidOperationException)
                    {
                        provider.Unbind(preview, capture);
                        preview.Dispose();
                        preview = null;
                        previewTarget.RecordingStopped(sessionId, $"Cameravoorbeeld niet beschikbaar: {ex.Message}");
                        provider.BindToLifecycle(activity, CameraSelector.DefaultFrontCamera, capture);
                    }
                }
                else
                {
                    provider.BindToLifecycle(activity, CameraSelector.DefaultFrontCamera, capture);
                }
                stopToken.ThrowIfCancellationRequested();

                var output = new FileOutputOptions.Builder(new Java.IO.File(path)).Build();
                var executor = ContextCompat.GetMainExecutor(activity)
                    ?? throw new InvalidOperationException("De Android-uitvoeringsqueue is niet beschikbaar.");
                var listener = new RecordingListener(() =>
                {
                    started();
                    if (preview is null || previewTarget is null || stopToken.IsCancellationRequested
                        || !previewTarget.IsArmed(sessionId))
                    {
                        return;
                    }
                    try
                    {
                        var nativeView = previewTarget.Handler?.PlatformView as PreviewView
                            ?? throw new InvalidOperationException("Het cameravoorbeeld is nog niet beschikbaar.");
                        preview.SurfaceProvider = nativeView.SurfaceProvider
                            ?? throw new InvalidOperationException("Het cameravoorbeeld heeft geen oppervlak.");
                        if (stopToken.IsCancellationRequested || !previewTarget.IsArmed(sessionId))
                        {
                            preview.SurfaceProvider = null;
                            return;
                        }
                        previewTarget.RecordingStarted(sessionId);
                    }
                    catch (Exception ex) when (ex is Java.Lang.Exception or InvalidOperationException)
                    {
                        previewTarget.RecordingStopped(sessionId, $"Cameravoorbeeld mislukt: {ex.Message}");
                        previewFailure.TrySetResult(ex);
                    }
                }, finalized, audioFailure, mode);
                var pending = recorder.PrepareRecording(activity, output);
                if (mode == ReactionRecordingMode.VideoWithAudio)
                {
                    pending = pending.WithAudioEnabled();
                }
                recording = pending.Start(executor, listener);
            });

            var stopRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = stopToken.Register(() => stopRequested.TrySetResult());
            await Task.WhenAny(finalized.Task, stopRequested.Task, activityStopped.Task, audioFailure.Task, previewFailure.Task);

            Exception? stopError = null;
            if (preview is not null)
            {
                try
                {
                    await MainThread.InvokeOnMainThreadAsync(() =>
                    {
                        preview.SurfaceProvider = null;
                        previewTarget?.RecordingStopped(sessionId);
                    });
                }
                catch (Exception ex)
                {
                    stopError ??= ex;
                }
            }
            if (!finalized.Task.IsCompleted)
            {
                try
                {
                    await MainThread.InvokeOnMainThreadAsync(() => recording!.Stop());
                }
                catch (Exception ex)
                {
                    stopError ??= ex;
                }
            }

            var error = await finalized.Task;
            error ??= stopError;
            if (audioFailure.Task.IsCompletedSuccessfully)
            {
                error ??= await audioFailure.Task;
            }
            if (previewFailure.Task.IsCompletedSuccessfully)
            {
                error ??= await previewFailure.Task;
            }
            if (error is null && activityStopped.Task.IsCompleted && !stopToken.IsCancellationRequested)
            {
                error = new InvalidOperationException("De Android-activiteit is gestopt tijdens de opname.");
            }
            if (error is null && mode == ReactionRecordingMode.VideoWithAudio && !HasAudioTrack(path))
            {
                error = new InvalidOperationException("De opname bevat geen geldig geluidsspoor.");
            }
            result = error is null
                ? new(sessionId, ReactionRecordingStatus.Completed, path)
                : new(sessionId, ReactionRecordingStatus.Failed, Error: error.Message);
        }
        catch (OperationCanceledException) when (stopToken.IsCancellationRequested)
        {
            result = new(sessionId, ReactionRecordingStatus.Cancelled);
        }
        catch (Exception ex)
        {
            result = new(sessionId, ReactionRecordingStatus.Failed, Error: ex.Message);
        }
        finally
        {
            try
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    var errors = new List<string>();
                    if (observer is not null)
                    {
                        try
                        {
                            application.UnregisterActivityLifecycleCallbacks(observer);
                        }
                        catch (Exception ex)
                        {
                            errors.Add(ex.Message);
                        }
                    }
                    if (previewTarget is not null && surfaceLost is not null)
                    {
                        previewTarget.SurfaceLost -= surfaceLost;
                    }
                    if (previewTarget is not null && surfaceRevoked is not null)
                    {
                        previewTarget.SurfaceRevoked -= surfaceRevoked;
                    }
                    if (provider is not null && capture is not null)
                    {
                        try
                        {
                            if (preview is not null)
                            {
                                preview.SurfaceProvider = null;
                                provider.Unbind(preview, capture);
                            }
                            else
                            {
                                provider.Unbind(capture);
                            }
                            previewTarget?.RecordingStopped(sessionId);
                        }
                        catch (Exception ex)
                        {
                            errors.Add(ex.Message);
                        }
                    }
                    foreach (var resource in new IDisposable?[] { recording, preview, capture, recorder })
                    {
                        try
                        {
                            resource?.Dispose();
                        }
                        catch (Exception ex)
                        {
                            errors.Add(ex.Message);
                        }
                    }
                    if (errors.Count != 0)
                    {
                        throw new InvalidOperationException(string.Join("; ", errors));
                    }
                });
            }
            catch (Exception ex)
            {
                released = false;
                result = new(sessionId, ReactionRecordingStatus.Failed,
                    Error: $"Camera vrijgeven mislukt: {ex.Message}");
            }
            observer?.ClearActivity();
            activity = null;
            observer = null;
            recording = null;
            capture = null;
            recorder = null;
            provider = null;
            preview = null;
        }

        return new(result, released);
    }

    private static bool HasAudioTrack(string path)
    {
        using var extractor = new Android.Media.MediaExtractor();
        try
        {
            extractor.SetDataSource(path);
            for (var index = 0; index < extractor.TrackCount; index++)
            {
                using var format = extractor.GetTrackFormat(index);
                if (format?.GetString(Android.Media.MediaFormat.KeyMime)?.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) == true)
                {
                    extractor.SelectTrack(index);
                    return extractor.SampleTime >= 0;
                }
            }
            return false;
        }
        finally
        {
            extractor.Release();
        }
    }

    private sealed class RecordingListener(
        Action started, TaskCompletionSource<Exception?> finalized,
        TaskCompletionSource<Exception> audioFailure, ReactionRecordingMode mode)
        : Java.Lang.Object, AndroidX.Core.Util.IConsumer
    {
        public void Accept(Java.Lang.Object? value)
        {
            if (mode == ReactionRecordingMode.VideoWithAudio && value is VideoRecordEvent recordEvent)
            {
                var state = recordEvent.RecordingStats.AudioStats.AudioState;
                if (state is AudioStats.AudioStateEncoderError or AudioStats.AudioStateSourceError
                    or AudioStats.AudioStateSourceSilenced or AudioStats.AudioStateMuted)
                {
                    audioFailure.TrySetResult(new InvalidOperationException($"Microfoonopname mislukt (status {state})."));
                }
            }
            if (value is VideoRecordEvent.Finalize completion)
            {
                finalized.TrySetResult(completion.Error == 0
                    ? null
                    : new InvalidOperationException($"CameraX-opname mislukt (foutcode {completion.Error})."));
            }
            else if (value is VideoRecordEvent.Start && !finalized.Task.IsCompleted)
            {
                started();
            }
        }
    }

    private sealed class ActivityObserver(
        Activity activity, TaskCompletionSource stopped)
        : Java.Lang.Object, AndroidApplication.IActivityLifecycleCallbacks
    {
        private Activity? _activity = activity;

        public void ClearActivity() => _activity = null;
        public void OnActivityStopped(Activity activity)
        {
            if (activity.Equals(_activity))
            {
                stopped.TrySetResult();
            }
        }
        public void OnActivityDestroyed(Activity activity) => OnActivityStopped(activity);
        public void OnActivityCreated(Activity activity, Bundle? savedInstanceState) { }
        public void OnActivityStarted(Activity activity) { }
        public void OnActivityResumed(Activity activity) { }
        public void OnActivityPaused(Activity activity) { }
        public void OnActivitySaveInstanceState(Activity activity, Bundle outState) { }
    }
}
#else
namespace ChristmasBox.Services;

public sealed class ReactionRecordingTestService : IReactionRecordingTestService
{
    public event EventHandler<ReactionRecordingOutcome>? RecordingFailed { add { } remove { } }
    public Task<ReactionRecordingOutcome> StartRecordingAsync(Guid sessionId, string outputPath, CancellationToken cancellationToken = default, ReactionRecordingOptions? options = null) =>
        Task.FromResult(new ReactionRecordingOutcome(sessionId, ReactionRecordingStatus.Failed, Error: "CameraX is alleen beschikbaar op Android."));
    public Task<ReactionRecordingOutcome> StopRecordingAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ReactionRecordingOutcome(sessionId, ReactionRecordingStatus.SessionMismatch));
}
#endif
