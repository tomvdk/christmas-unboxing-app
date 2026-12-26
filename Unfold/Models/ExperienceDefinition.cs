namespace Unfold.Models;

public sealed record ExperienceDefinition(
    string VideoName,
    IThemeDefinition Theme,
    string EndingTitle,
    string EndingMessage);
