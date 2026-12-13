using ChristmasBox.Models;
using System.Windows.Input;

namespace ChristmasBox.ViewModels;

public sealed class ExperienceChoiceViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private bool _isSelected;

    public ExperienceChoiceViewModel(
        IThemeDefinition theme,
        string title,
        string description,
        ICommand selectCommand)
    {
        Theme = theme;
        Title = title;
        Description = description;
        SelectCommand = selectCommand;
    }

    public IThemeDefinition Theme { get; }
    public string Title { get; }
    public string Description { get; }
    public string BackgroundImage => Theme.BackgroundImage;
    public ICommand SelectCommand { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
