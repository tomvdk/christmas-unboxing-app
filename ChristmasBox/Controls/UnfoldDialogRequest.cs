namespace ChristmasBox.Controls;

public enum UnfoldDialogButtonStyle
{
    Primary,
    Secondary,
    Danger
}

public sealed record UnfoldDialogButton(string Text, UnfoldDialogButtonStyle Style, bool IsConfirmed);

public abstract class UnfoldDialogRequest
{
    protected UnfoldDialogRequest(string title, string message, IReadOnlyList<UnfoldDialogButton> buttons)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(buttons);
        Title = title;
        Message = message;
        Buttons = buttons;
    }

    public string Title { get; }
    public string Message { get; }
    public IReadOnlyList<UnfoldDialogButton> Buttons { get; }
    public virtual bool HasInput => false;
    public virtual string InitialValue => string.Empty;
}

public sealed class UnfoldActionDialog : UnfoldDialogRequest
{
    public UnfoldActionDialog(string title, string message, string action)
        : base(title, message, [new(action, UnfoldDialogButtonStyle.Primary, true)])
    {
    }

    public UnfoldActionDialog(string title, string message, IReadOnlyList<UnfoldDialogButton> actions)
        : base(title, message, actions)
    {
    }
}

public sealed class UnfoldConfirmationDialog : UnfoldDialogRequest
{
    public UnfoldConfirmationDialog(string title, string message, string cancel, string confirm,
        bool isDestructive = false)
        : base(title, message,
        [
            new(cancel, isDestructive ? UnfoldDialogButtonStyle.Primary : UnfoldDialogButtonStyle.Secondary, false),
            new(confirm, isDestructive ? UnfoldDialogButtonStyle.Danger : UnfoldDialogButtonStyle.Primary, true)
        ])
    {
    }
}

public sealed class UnfoldPromptDialog : UnfoldDialogRequest
{
    private readonly string _initialValue;

    public UnfoldPromptDialog(string title, string message, string accept, string cancel, string initialValue)
        : base(title, message,
        [
            new(accept, UnfoldDialogButtonStyle.Primary, true),
            new(cancel, UnfoldDialogButtonStyle.Secondary, false)
        ])
    {
        _initialValue = initialValue;
    }

    public override bool HasInput => true;
    public override string InitialValue => _initialValue;
}

public readonly record struct UnfoldDialogResult(
    bool IsConfirmed, string? Text, UnfoldDialogButton? SelectedButton = null);
