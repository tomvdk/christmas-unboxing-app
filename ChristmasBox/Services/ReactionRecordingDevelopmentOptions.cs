namespace ChristmasBox.Services;

public static class ReactionRecordingDevelopmentOptions
{
#if DEBUG
    public const bool EnableReactionRecordingIntegration = true;
#else
    public const bool EnableReactionRecordingIntegration = false;
#endif
}
