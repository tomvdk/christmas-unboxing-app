using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using ChristmasBox.Views;
using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;

namespace ChristmasBox;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseMauiCommunityToolkit()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
				fonts.AddFont("Outfit-Medium.ttf", "OutfitMedium");
				fonts.AddFont("Outfit-Light.ttf", "OutfitLight");
			});

#if ANDROID
		builder.ConfigureMauiHandlers(handlers =>
			handlers.AddHandler<Controls.CameraRecordingPreview, Platforms.Android.CameraRecordingPreviewHandler>());
#endif

		if (OperatingSystem.IsAndroidVersionAtLeast(26))
		{
			builder.UseMauiCommunityToolkitMediaElement(isAndroidForegroundServiceEnabled: false);
		}

		// Dependency injection:
		// - BluetoothService als singleton zodat de BLE-verbinding de hele app-lifetime meegaat.
		// - MainViewModel als singleton zodat de status behouden blijft bij navigatie.
		builder.Services.AddSingleton<IBluetoothService, BluetoothService>();
		builder.Services.AddSingleton<IVideoCatalogService, VideoCatalogService>();
		builder.Services.AddSingleton<IPreferences>(_ => Preferences.Default);
		builder.Services.AddSingleton<ThemeRegistry>();
		builder.Services.AddSingleton<ThemeManager>();
		builder.Services.AddSingleton(_ => new ExperienceRepository(FileSystem.AppDataDirectory));
		builder.Services.AddSingleton<WelcomeViewModel>();
		builder.Services.AddSingleton<WelcomePage>();
		builder.Services.AddSingleton<ExperiencesViewModel>();
		builder.Services.AddSingleton<ExperiencesPage>();
		builder.Services.AddSingleton<ExperienceDetailPage>();
		builder.Services.AddSingleton<MainViewModel>();
		builder.Services.AddSingleton<ExperienceWizardViewModel>();
		builder.Services.AddSingleton<MainPage>();
		builder.Services.AddTransient<DeviceSelectionViewModel>();
		builder.Services.AddTransient<DeviceSelectionPage>();
		builder.Services.AddSingleton<IReactionRecordingTestService, ReactionRecordingTestService>();
#if ANDROID
		builder.Services.AddSingleton<IReactionGalleryStore>(_ => new MediaStoreReactionGalleryStore());
		builder.Services.AddSingleton(sp => new ReactionGalleryPublisher(sp.GetRequiredService<IReactionGalleryStore>()));
#endif
		builder.Services.AddSingleton(sp => new ReactionRecordingCoordinator(
			sp.GetRequiredService<IReactionRecordingTestService>(),
			sp.GetRequiredService<ILogger<ReactionRecordingCoordinator>>(),
			MainThread.BeginInvokeOnMainThread,
			async () => await Permissions.CheckStatusAsync<Permissions.Camera>() == PermissionStatus.Granted,
			id =>
			{
#if ANDROID
				var directory = Android.App.Application.Context.NoBackupFilesDir?.AbsolutePath
					?? throw new InvalidOperationException("De niet-geback-upte privémap is niet beschikbaar.");
				return Path.Combine(directory, "reactions", $"reaction-{id:N}.mp4");
#else
				throw new PlatformNotSupportedException("Camera-opnames zijn alleen beschikbaar op Android.");
#endif
			},
			microphonePermissionGranted: async () => await Permissions.CheckStatusAsync<Permissions.Microphone>() == PermissionStatus.Granted
#if ANDROID
			, publishRecording: sp.GetRequiredService<ReactionGalleryPublisher>().PublishAsync,
			reportGalleryFailure: () => MainThread.BeginInvokeOnMainThread(() =>
			{
				try
				{
					Android.Widget.Toast.MakeText(Android.App.Application.Context,
						"Opslaan in Galerij mislukt. De opname blijft privé bewaard.",
						Android.Widget.ToastLength.Long)?.Show();
				}
				catch (Exception ex)
				{
					sp.GetRequiredService<ILogger<ReactionRecordingCoordinator>>()
						.LogError(ex, "Galerijmelding tonen mislukt.");
				}
			})
#endif
			));
		builder.Services.AddTransient<CameraRecordingTestPage>();

#if DEBUG
		builder.Logging.AddDebug();
#if ANDROID
		builder.Logging.AddProvider(new RecordingLogcatProvider());
#endif
#endif

		return builder.Build();
	}

#if ANDROID && DEBUG
	private sealed class RecordingLogcatProvider : ILoggerProvider
	{
		public ILogger CreateLogger(string categoryName) => new RecordingLogcatLogger(
			categoryName == typeof(ReactionRecordingCoordinator).FullName
			|| categoryName == typeof(MainPage).FullName);

		public void Dispose() { }
	}

	private sealed class RecordingLogcatLogger(bool enabled) : ILogger
	{
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
		public bool IsEnabled(LogLevel logLevel) => enabled && logLevel >= LogLevel.Information
			&& logLevel != LogLevel.None;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
			Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (!IsEnabled(logLevel)) return;
			var message = formatter(state, exception);
			if (exception is not null) message += $"{Environment.NewLine}{exception}";
			if (logLevel >= LogLevel.Error) Android.Util.Log.Error("UnfoldRecording", message);
			else if (logLevel == LogLevel.Warning) Android.Util.Log.Warn("UnfoldRecording", message);
			else Android.Util.Log.Info("UnfoldRecording", message);
		}
	}
#endif
}
