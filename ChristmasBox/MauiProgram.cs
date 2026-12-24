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
		builder.Services.AddTransient<CameraRecordingTestPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
