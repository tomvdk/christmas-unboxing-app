using ChristmasBox.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ChristmasBox.ViewModels;

public partial class ExperienceDetailViewModel : ObservableObject
{
    private readonly IVideoCatalogService _videos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty]
    private string _videoName = "Video laden…";

    public ExperienceDetailViewModel(ExperienceCardViewModel card, IVideoCatalogService videos)
    {
        Card = card;
        _videos = videos;
    }

    public ExperienceCardViewModel Card { get; }
    public bool IsNotBusy => !IsBusy;
    public string EndingTitle => string.IsNullOrWhiteSpace(Card.Experience.EndingTitle)
        ? "Geen titel" : Card.Experience.EndingTitle;
    public string EndingMessage => string.IsNullOrWhiteSpace(Card.Experience.EndingMessage)
        ? "Geen boodschap" : Card.Experience.EndingMessage;

    public async Task LoadVideoAsync()
    {
        var videos = await _videos.LoadAsync();
        VideoName = videos.FirstOrDefault(video =>
            ExperienceWizardViewModel.GetVideoId(video) == Card.Experience.VideoId)?.Name
            ?? "Video niet beschikbaar";
    }
}
