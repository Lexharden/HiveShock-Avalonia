using Avalonia.Controls;
using Avalonia.Interactivity;
using HiveShock.Mobile.ViewModels.Overlays;

namespace HiveShock.Mobile.Pages;

public partial class OverlaysPage : ContentPage
{
    public OverlaysPage()
    {
        InitializeComponent();
    }

    private OverlaysViewModel? Vm => DataContext as OverlaysViewModel;

    /// <summary>La IP de la wifi puede haber cambiado mientras no se miraba esta página.</summary>
    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Vm?.RefreshAddress();
    }

    private async void OnDesign(object? sender, RoutedEventArgs e)
    {
        if (Vm is { } vm && Navigation != null && sender is Control { Tag: string key })
        {
            await Navigation.PushAsync(new OverlayDesignerPage { DataContext = vm.CreateDesigner(key) });
        }
    }
}
