using ChristmasBox.ViewModels;

namespace ChristmasBox.Views;

public partial class MainPage : ContentPage
{
    // De ViewModel wordt via dependency injection aangeleverd (zie MauiProgram.cs).
    public MainPage(MainViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
