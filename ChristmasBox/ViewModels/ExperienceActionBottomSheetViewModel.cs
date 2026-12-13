namespace ChristmasBox.ViewModels;

public sealed class ExperienceActionBottomSheetViewModel
{
    public ExperienceActionBottomSheetViewModel(string title, IReadOnlyList<ExperienceActionItem> actions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(actions);
        Title = title;
        Actions = actions;
    }

    public string Title { get; }
    public IReadOnlyList<ExperienceActionItem> Actions { get; }
}

public sealed class ExperienceActionItem : EventArgs
{
    public ExperienceActionItem(string title, string icon, Func<Task> executeAsync, bool isDestructive = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(icon);
        ArgumentNullException.ThrowIfNull(executeAsync);
        Title = title;
        Icon = icon;
        ExecuteAsync = executeAsync;
        IsDestructive = isDestructive;
    }

    public string Title { get; }
    public string Icon { get; }
    public bool IsDestructive { get; }
    public Func<Task> ExecuteAsync { get; }
}
