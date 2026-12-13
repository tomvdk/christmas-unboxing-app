namespace ChristmasBox.Models.Library;

public sealed record ExperienceDefinition(
    Guid Id,
    string Name,
    ThemeCategory ThemeCategory,
    ThemeVariant ThemeVariant,
    string VideoId,
    string EndingTitle,
    string EndingMessage,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastModifiedAt,
    PlaybackOrientation PlaybackOrientation = PlaybackOrientation.Portrait);
