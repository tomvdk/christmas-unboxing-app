using ChristmasBox.Controls;

namespace ChristmasBox.Tests;

public sealed class UnfoldDialogTests
{
    [Fact]
    public void DestructiveConfirmationKeepsSafeActionPrimaryAndOnlyConfirmsDangerAction()
    {
        var dialog = new UnfoldConfirmationDialog(
            "Verhaal verlaten?", "Je wijzigingen worden niet bewaard.",
            "Verder bewerken", "Verlaten", isDestructive: true);

        Assert.Collection(dialog.Buttons,
            button =>
            {
                Assert.Equal("Verder bewerken", button.Text);
                Assert.Equal(UnfoldDialogButtonStyle.Primary, button.Style);
                Assert.False(button.IsConfirmed);
            },
            button =>
            {
                Assert.Equal("Verlaten", button.Text);
                Assert.Equal(UnfoldDialogButtonStyle.Danger, button.Style);
                Assert.True(button.IsConfirmed);
            });
    }

    [Fact]
    public void PromptPreservesInitialTextAndCancellationDoesNotConfirm()
    {
        var dialog = new UnfoldPromptDialog(
            "Video", "Naam:", "Opslaan", "Annuleren", "Mijn video");

        Assert.True(dialog.HasInput);
        Assert.Equal("Mijn video", dialog.InitialValue);
        Assert.True(dialog.Buttons[0].IsConfirmed);
        Assert.False(dialog.Buttons[1].IsConfirmed);
    }
}
