namespace Unfold;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
#if !DEBUG
		Navigating += (_, args) =>
		{
		    if (CameraPocRouteGuard.IsBlocked(args.Target.Location.OriginalString))
		    {
		        args.Cancel();
		    }
		};
#endif
	}
}
