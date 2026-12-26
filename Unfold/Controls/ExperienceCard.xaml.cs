namespace ChristmasBox.Controls;

public partial class ExperienceCard : ContentView
{
    public ExperienceCard() => InitializeComponent();

    public event EventHandler? OpenRequested;
    private void OnOpenClicked(object? sender, EventArgs e) => OpenRequested?.Invoke(this, e);
}
