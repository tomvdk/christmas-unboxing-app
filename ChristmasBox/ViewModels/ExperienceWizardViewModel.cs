using System.Collections.ObjectModel;
using ChristmasBox.Models;
using ChristmasBox.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;

namespace ChristmasBox.ViewModels;

public partial class ExperienceWizardViewModel : ObservableObject
{
    private const string EndingTitlePreferenceKey = "unfold.experience.endingTitle";
    private const string EndingMessagePreferenceKey = "unfold.experience.endingMessage";
    private const int StepCount = 6;

    private readonly MainViewModel _experience;
    private readonly ThemeManager _themeManager;
    private readonly ThemeRegistry _themeRegistry;
    private readonly IPreferences _preferences;
    private readonly ILogger<ExperienceWizardViewModel> _logger;

    [ObservableProperty]
    private WizardStep _currentStep = WizardStep.Occasion;

    [ObservableProperty]
    private ExperienceChoiceViewModel? _selectedOccasion;

    [ObservableProperty]
    private ExperienceChoiceViewModel? _selectedMood;

    [ObservableProperty]
    private bool _isEndingPreviewVisible;

    [ObservableProperty]
    private ExperienceDefinition? _previewExperience;

    public ExperienceWizardViewModel(
        MainViewModel experience,
        ThemeManager themeManager,
        ThemeRegistry themeRegistry,
        IPreferences preferences,
        ILogger<ExperienceWizardViewModel> logger)
    {
        _experience = experience;
        _themeManager = themeManager;
        _themeRegistry = themeRegistry;
        _preferences = preferences;
        _logger = logger;

        Experience.EndingTitle = preferences.Get(EndingTitlePreferenceKey, Experience.EndingTitle);
        Experience.EndingMessage = preferences.Get(EndingMessagePreferenceKey, Experience.EndingMessage);

        Occasions = new ObservableCollection<ExperienceChoiceViewModel>(
            themeRegistry.Categories.Select(category =>
            {
                var theme = themeRegistry.Get(category, themeRegistry.GetVariants(category)[0]);
                return new ExperienceChoiceViewModel(
                    theme, GetOccasionTitle(category), GetOccasionDescription(category), SelectChoiceCommand);
            }));
        Moods = new ObservableCollection<ExperienceChoiceViewModel>();

        var currentTheme = themeManager.CurrentTheme;
        _selectedOccasion = Occasions.First(choice => choice.Theme.Category == currentTheme.Category);
        _selectedOccasion.IsSelected = true;
        PopulateMoods(currentTheme.Category, currentTheme.Variant);

        Experience.PropertyChanged += OnExperiencePropertyChanged;
    }

    public MainViewModel Experience => _experience;
    public ObservableCollection<ExperienceChoiceViewModel> Occasions { get; }
    public ObservableCollection<ExperienceChoiceViewModel> Moods { get; }
    public IReadOnlyList<WizardProgressSegment> ProgressSegments { get; } =
        Enum.GetValues<WizardStep>().Select(step => new WizardProgressSegment(step)).ToArray();

    public bool IsOccasionStep => CurrentStep == WizardStep.Occasion;
    public bool IsMoodStep => CurrentStep == WizardStep.Mood;
    public bool IsVideoStep => CurrentStep == WizardStep.Video;
    public bool IsPersonalMessageStep => CurrentStep == WizardStep.PersonalMessage;
    public bool IsDeviceStep => CurrentStep == WizardStep.Device;
    public bool IsSummaryStep => CurrentStep == WizardStep.Summary;
    public bool CanGoBack => CurrentStep != WizardStep.Occasion;
    public bool CanShowNext => CurrentStep != WizardStep.Summary;

    public bool CanGoNext => CurrentStep switch
    {
        WizardStep.Occasion => SelectedOccasion is not null,
        WizardStep.Mood => SelectedMood is not null,
        WizardStep.Video => Experience.SelectedVideo is not null,
        WizardStep.PersonalMessage => true,
        WizardStep.Device => Experience.IsConnected,
        _ => false
    };

    public bool CanStartExperience => Experience.SetReadyForBoxingCommand.CanExecute(null);
    public bool HasValidationMessage => !string.IsNullOrEmpty(ValidationMessage);

    public string ProgressText => $"Stap {(int)CurrentStep + 1} van {StepCount}";
    public double Progress => ((int)CurrentStep + 1d) / StepCount;

    public string StepTitle => CurrentStep switch
    {
        WizardStep.Occasion => "Kies de gelegenheid",
        WizardStep.Mood => "Kies de sfeer",
        WizardStep.Video => "Kies een video",
        WizardStep.PersonalMessage => "Voeg een persoonlijke boodschap toe",
        WizardStep.Device => "Verbind je Unfold-apparaat",
        WizardStep.Summary => "Jouw verrassing",
        _ => throw new ArgumentOutOfRangeException(nameof(CurrentStep))
    };

    public string StepDescription => CurrentStep switch
    {
        WizardStep.Occasion => "Wat vieren we?",
        WizardStep.Mood => "Kies het gevoel dat je wilt overbrengen.",
        WizardStep.Video => "Kies de video die het verhaal vertelt.",
        WizardStep.PersonalMessage => "Maak het laatste moment persoonlijk.",
        WizardStep.Device => "Verbind de doos die jouw verrassing onthult.",
        WizardStep.Summary => "Alles is klaar voor de onthulling.",
        _ => string.Empty
    };

    public string NextButtonText => CurrentStep == WizardStep.Device
        ? "Samenvatting"
        : "Volgende";

    public string ValidationMessage => CanGoNext || CurrentStep == WizardStep.Summary
        ? string.Empty
        : CurrentStep switch
        {
            WizardStep.Video => "Kies een video om verder te gaan.",
            WizardStep.Device => "Verbind een Unfold-apparaat om verder te gaan.",
            _ => "Kies een optie om verder te gaan."
        };

    public void SavePersonalMessage()
    {
        try
        {
            _preferences.Set(EndingTitlePreferenceKey, Experience.EndingTitle);
            _preferences.Set(EndingMessagePreferenceKey, Experience.EndingMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The personal experience message could not be saved.");
            Experience.StatusText = "Je persoonlijke boodschap kon niet worden opgeslagen.";
        }
    }

    public void HandleBack()
    {
        if (IsEndingPreviewVisible)
        {
            CloseEndingPreviewCommand.Execute(null);
        }
        else if (Experience.IsReadyForBoxing || Experience.IsVideoVisible || Experience.IsEndingVisible)
        {
            Experience.CancelReadyCommand.Execute(null);
        }
        else if (PreviousStepCommand.CanExecute(null))
        {
            PreviousStepCommand.Execute(null);
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void PreviousStep()
    {
        if (!CanGoBack)
        {
            return;
        }

        if (CurrentStep == WizardStep.PersonalMessage)
        {
            SavePersonalMessage();
        }
        CurrentStep--;
    }

    [RelayCommand]
    private void SelectChoice(ExperienceChoiceViewModel choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        if (IsOccasionStep)
        {
            SelectedOccasion = choice;
        }
        else if (IsMoodStep)
        {
            SelectedMood = choice;
        }
    }

    [RelayCommand]
    private void ShowEndingPreview()
    {
        if (!IsSummaryStep || Experience.SelectedVideo is not { } video)
        {
            return;
        }

        PreviewExperience = _themeManager.CreateExperience(
            video.Name, Experience.EndingTitle, Experience.EndingMessage);
        IsEndingPreviewVisible = true;
    }

    [RelayCommand]
    private void CloseEndingPreview() => IsEndingPreviewVisible = false;

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void NextStep()
    {
        if (!CanGoNext)
        {
            return;
        }

        if (CurrentStep == WizardStep.PersonalMessage)
        {
            SavePersonalMessage();
        }
        CurrentStep = (WizardStep)((int)CurrentStep + 1);
    }

    partial void OnCurrentStepChanged(WizardStep value)
    {
        foreach (var segment in ProgressSegments)
        {
            segment.IsReached = segment.Step <= value;
        }
        OnPropertyChanged(nameof(IsOccasionStep));
        OnPropertyChanged(nameof(IsMoodStep));
        OnPropertyChanged(nameof(IsVideoStep));
        OnPropertyChanged(nameof(IsPersonalMessageStep));
        OnPropertyChanged(nameof(IsDeviceStep));
        OnPropertyChanged(nameof(IsSummaryStep));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanShowNext));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(StepTitle));
        OnPropertyChanged(nameof(StepDescription));
        OnPropertyChanged(nameof(NextButtonText));
        NotifyNavigationState();
    }

    partial void OnSelectedOccasionChanged(ExperienceChoiceViewModel? value)
    {
        SetSelected(Occasions, value);
        if (value is not null)
        {
            var availableVariants = _themeManager.GetVariants(value.Theme.Category);
            var variant = availableVariants.Contains(Experience.SelectedThemeVariant)
                ? Experience.SelectedThemeVariant
                : availableVariants[0];
            PopulateMoods(value.Theme.Category, variant);
        }
        NotifyNavigationState();
    }

    partial void OnSelectedMoodChanged(ExperienceChoiceViewModel? value)
    {
        SetSelected(Moods, value);
        if (value is not null)
        {
            _experience.SelectTheme(value.Theme.Category, value.Theme.Variant);
        }
        NotifyNavigationState();
    }

    private void PopulateMoods(ThemeCategory category, ThemeVariant selectedVariant)
    {
        Moods.Clear();
        foreach (var variant in _themeManager.GetVariants(category))
        {
            var theme = _themeRegistry.Get(category, variant);
            Moods.Add(new ExperienceChoiceViewModel(theme, theme.Title, theme.Description, SelectChoiceCommand));
        }

        SelectedMood = Moods.FirstOrDefault(choice => choice.Theme.Variant == selectedVariant)
            ?? Moods.First();
    }

    private void OnExperiencePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.EndingTitle) or nameof(MainViewModel.EndingMessage))
        {
            SavePersonalMessage();
        }
        NotifyNavigationState();
    }

    private void NotifyNavigationState()
    {
        OnPropertyChanged(nameof(CanGoNext));
        OnPropertyChanged(nameof(CanStartExperience));
        OnPropertyChanged(nameof(ValidationMessage));
        OnPropertyChanged(nameof(HasValidationMessage));
        NextStepCommand.NotifyCanExecuteChanged();
        PreviousStepCommand.NotifyCanExecuteChanged();
    }

    private static void SetSelected(
        IEnumerable<ExperienceChoiceViewModel> choices,
        ExperienceChoiceViewModel? selected)
    {
        foreach (var choice in choices)
        {
            choice.IsSelected = ReferenceEquals(choice, selected);
        }
    }

    private static string GetOccasionTitle(ThemeCategory category) => category switch
    {
        ThemeCategory.Christmas => "🎄 Kerst",
        ThemeCategory.Birthday => "🎂 Verjaardag",
        ThemeCategory.Invitation => "🎟️ Uitnodiging",
        _ => category.ToString()
    };

    private static string GetOccasionDescription(ThemeCategory category) => category switch
    {
        ThemeCategory.Christmas => "Een vleugje magie voor een bijzonder moment.",
        ThemeCategory.Birthday => "Maak hun speciale dag onvergetelijk.",
        ThemeCategory.Invitation => "De perfecte sfeer voor een bijzondere uitnodiging.",
        _ => "Maak een verrassing om te onthouden."
    };
}

public sealed class WizardProgressSegment : ObservableObject
{
    private bool _isReached;

    public WizardProgressSegment(WizardStep step)
    {
        Step = step;
        _isReached = step == WizardStep.Occasion;
    }

    public WizardStep Step { get; }

    public bool IsReached
    {
        get => _isReached;
        internal set => SetProperty(ref _isReached, value);
    }
}
