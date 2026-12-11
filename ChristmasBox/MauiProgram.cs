using ChristmasBox.Services;
using ChristmasBox.ViewModels;
using ChristmasBox.Views;
using Microsoft.Extensions.Logging;

namespace ChristmasBox;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		// Dependency injection:
		// - BluetoothService als singleton zodat de BLE-verbinding de hele app-lifetime meegaat.
		// - MainViewModel als singleton zodat de status behouden blijft bij navigatie.
		builder.Services.AddSingleton<IBluetoothService, BluetoothService>();
		builder.Services.AddSingleton<MainViewModel>();
		builder.Services.AddSingleton<MainPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
