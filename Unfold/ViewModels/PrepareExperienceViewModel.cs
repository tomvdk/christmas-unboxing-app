using CommunityToolkit.Mvvm.ComponentModel;

namespace ChristmasBox.ViewModels;

public partial class PrepareExperienceViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isActive;

    public string ProgressText => "Stap 2 van 2";
    public string StepTitle => "Jouw verhaal";
    public string StepDescription => "Alles is klaar voor de onthulling.";

    public void Start() => IsActive = true;
    public void Stop() => IsActive = false;
}
