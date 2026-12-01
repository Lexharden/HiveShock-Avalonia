using Avalonia.Controls;
using Avalonia.Interactivity;
using HiveShock.Mobile.ViewModels;

namespace HiveShock.Mobile.Pages;

public partial class SettingsPage : ContentPage
{
    public SettingsPage()
    {
        InitializeComponent();
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    /// <summary>El usuario de TikTok se guarda al terminar de escribirlo (y siempre al conectar).</summary>
    private void OnTikTokLostFocus(object? sender, RoutedEventArgs e) => Vm?.SaveTikTokUserCommand.Execute(null);

    private async void OnOpenModeration(object? sender, RoutedEventArgs e)
    {
        if (Vm is { } vm && Navigation != null)
        {
            vm.Moderation.Refresh();
            await Navigation.PushAsync(new ModerationPage { DataContext = vm.Moderation });
        }
    }

    private async void OnOpenOverlays(object? sender, RoutedEventArgs e)
    {
        if (Vm is { } vm && Navigation != null)
        {
            await Navigation.PushAsync(new OverlaysPage { DataContext = vm.Overlays });
        }
    }

    private async void OnOpenLog(object? sender, RoutedEventArgs e)
    {
        if (Vm is { } vm && Navigation != null)
        {
            await Navigation.PushAsync(new LogPage { DataContext = vm });
        }
    }
}
