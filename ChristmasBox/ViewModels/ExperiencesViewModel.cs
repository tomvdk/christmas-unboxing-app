using System.Collections.ObjectModel;
using ChristmasBox.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Maui.Graphics;
using SavedExperience = ChristmasBox.Models.Library.ExperienceDefinition;

namespace ChristmasBox.ViewModels;

public partial class ExperiencesViewModel : ObservableObject
{
    private readonly ExperienceRepository _repository;
    private readonly ThemeRegistry _themes;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private bool _hasLoaded;

    [ObservableProperty]
    private bool _hasLoadError;

    public ExperiencesViewModel(ExperienceRepository repository, ThemeRegistry themes)
    {
        _repository = repository;
        _themes = themes;
        Experiences.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
    }

    public ObservableCollection<ExperienceCardViewModel> Experiences { get; } = [];
    public bool IsEmpty => HasLoaded && !IsBusy && Experiences.Count == 0;
    public bool IsNotBusy => !IsBusy;

    public async Task LoadAsync()
    {
        try
        {
            var saved = await _repository.LoadAsync();
            var cards = saved.OrderByDescending(item => item.LastModifiedAt)
                .Select(item => new ExperienceCardViewModel(item, _themes.Get(item.ThemeCategory, item.ThemeVariant)))
                .ToArray();
            Experiences.Clear();
            foreach (var card in cards)
            {
                Experiences.Add(card);
            }
            HasLoaded = true;
            HasLoadError = false;
        }
        catch
        {
            HasLoadError = true;
            throw;
        }
    }

    public async Task DuplicateAsync(SavedExperience experience)
    {
        var now = DateTimeOffset.UtcNow;
        await _repository.SaveAsync(experience with
        {
            Id = Guid.NewGuid(),
            Name = $"{experience.Name} (Kopie)",
            CreatedAt = now,
            LastModifiedAt = now
        });
        await LoadAsync();
    }

    public async Task DeleteAsync(SavedExperience experience)
    {
        await _repository.DeleteAsync(experience.Id);
        await LoadAsync();
    }
}

public sealed class ExperienceCardViewModel
{
    public ExperienceCardViewModel(SavedExperience experience, Models.IThemeDefinition theme)
    {
        Experience = experience;
        Image = theme.BackgroundImage;
        Theme = theme.Title.Replace(" - ", " • ", StringComparison.Ordinal);
        AccentColor = Color.FromArgb(theme.AccentColor);
    }

    public SavedExperience Experience { get; }
    public string Name => Experience.Name;
    public string Image { get; }
    public string Theme { get; }
    public Color AccentColor { get; }
}
