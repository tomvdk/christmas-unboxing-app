using ChristmasBox.Services;

namespace ChristmasBox;

public partial class App : Application
{
	public App(ThemeManager themeManager)
	{
		InitializeComponent();
		themeManager.Initialize(Resources);
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new AppShell());
	}
}