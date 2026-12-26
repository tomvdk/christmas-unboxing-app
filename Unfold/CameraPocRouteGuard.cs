namespace Unfold;

internal static class CameraPocRouteGuard
{
    public static bool IsBlocked(string targetLocation)
    {
        var queryIndex = targetLocation.IndexOf('?');
        if (queryIndex >= 0)
        {
            targetLocation = targetLocation[..queryIndex];
        }

        return targetLocation
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => string.Equals(
                Uri.UnescapeDataString(segment),
                "CameraRecordingTestPage",
                StringComparison.OrdinalIgnoreCase));
    }
}
