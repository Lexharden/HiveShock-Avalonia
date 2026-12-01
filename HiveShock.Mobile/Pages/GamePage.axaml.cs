using Avalonia.Controls;
using Avalonia.Interactivity;
using HiveShock.Mobile.ViewModels;

namespace HiveShock.Mobile.Pages;

public partial class GamePage : ContentPage
{
    public GamePage()
    {
        InitializeComponent();
    }

    private async void OnOpenProfileEditor(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm && Navigation != null)
        {
            await Navigation.PushAsync(new ProfileAdvancedPage { DataContext = vm.Profile });
        }
    }
}
