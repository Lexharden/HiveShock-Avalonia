using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using HiveShock.Mobile.Services;
using HiveShock.Mobile.ViewModels;
using HiveShock.Mobile.Views;

namespace HiveShock.Android;

public partial class App : Avalonia.Application
{
    private MainViewModel? _main;

    public override void Initialize()
    {
        AndroidIntents.Register();
        AvaloniaXamlLoader.Load(this);
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        AndroidAssetSeed.CopyIfNeeded();
        // El idioma va antes que los ViewModels: arman textos al crearse.
        MobileLanguage.ApplyAtStartup();
        _main ??= new MainViewModel();

        if (ApplicationLifetime is IActivityApplicationLifetime activity)
        {
            activity.MainViewFactory = () => new MainView { DataContext = _main };
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            single.MainView = new MainView { DataContext = _main };
        }

        // Al salir de la app se guarda lo pendiente; al volver se relee lo que pudo cambiar fuera (permisos).
        if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime lifetime)
        {
            lifetime.Deactivated += (_, _) => _main?.OnPaused();
            lifetime.Activated += (_, _) => _main?.OnResumed();
        }

        MainActivity.PermissionsChanged += () => Dispatcher.UIThread.Post(() => _main?.OnResumed());
        base.OnFrameworkInitializationCompleted();
    }
}
