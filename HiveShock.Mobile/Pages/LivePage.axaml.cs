using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using HiveShock.Mobile.Views;

namespace HiveShock.Mobile.Pages;

public partial class LivePage : ContentPage
{
    public LivePage()
    {
        InitializeComponent();
    }

    private void OnOpenSettings(object? sender, RoutedEventArgs e) =>
        this.FindAncestorOfType<MainView>()?.SelectTab(3);
}
