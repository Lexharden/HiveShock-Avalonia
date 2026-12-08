using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Configuration;
using HiveShock.Logging;
using HiveShock.Mobile.Services;
using HiveShock.Updates;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

public sealed partial class AboutViewModel : ObservableObject
{
    public string AppName => ProductInfo.Name;
    public string Developer => ProductInfo.Vendor;
    public string WebsiteUrl => ProductInfo.Website;
    public string KoFiUrl => ProductInfo.KoFiUrl;
    /// <summary>Cambió el idioma: los textos calculados se vuelven a pedir.</summary>
    public void Relocalize() => OnPropertyChanged(string.Empty);

    public string VersionLabel => Loc.T("mobile.ui.version_label", ReadVersion());

    private static readonly TimeSpan AutoCheckEvery = TimeSpan.FromHours(20);

    private readonly MobilePreferences _prefs;
    private UpdateService? _updates;
    private string _updateUrl = "";

    public AboutViewModel(MobilePreferences prefs) => _prefs = prefs;

    /// <summary>Al abrir la app, como mucho una vez al día y sin molestar: si hay versión nueva se avisa en Directo.</summary>
    public async Task CheckOnStartAsync()
    {
        if (DateTime.UtcNow - _prefs.LastUpdateCheckUtc < AutoCheckEvery)
        {
            return;
        }

        _prefs.LastUpdateCheckUtc = DateTime.UtcNow;
        _prefs.Save();
        await CheckUpdateAsync().ConfigureAwait(true);
    }

    [ObservableProperty] private string _updateText = Loc.T("mobile.ui.comprueba_si_hay_una_version");
    [ObservableProperty] private bool _updateAvailable;
    [ObservableProperty] private bool _checking;
    [ObservableProperty] private string _newVersion = "";

    /// <summary>
    /// Solo avisa: en Android instalar es bajar el APK nuevo, así que se abre la página del release
    /// y la descarga la elige el usuario (igual que en escritorio, nada se baja solo).
    /// </summary>
    [RelayCommand]
    private async Task CheckUpdateAsync()
    {
        if (Checking)
        {
            return;
        }

        Checking = true;
        UpdateAvailable = false;
        UpdateText = Loc.T("mobile.ui.buscando");
        try
        {
            _updates ??= new UpdateService(new HttpClient(), ReadVersion(), new UpdateOptions { CheckOnStart = false });
            await _updates.CheckAsync().ConfigureAwait(true);
            if (_updates.Announceable is { } release)
            {
                _updateUrl = release.HtmlUrl;
                UpdateAvailable = true;
                UpdateText = Loc.T("mobile.ui.update_available", release.Version);
                NewVersion = release.Version;
            }
            else if (_updates.State == UpdateState.Failed)
            {
                UpdateText = string.IsNullOrWhiteSpace(_updates.Error) ? Loc.T("mobile.ui.no_se_pudo_comprobar") : _updates.Error;
            }
            else
            {
                UpdateText = Loc.T("mobile.ui.tienes_la_ultima_version");
            }
        }
        catch (Exception ex)
        {
            BridgeLog.Warn($"Actualizaciones: {ex.Message}");
            UpdateText = Loc.T("mobile.ui.no_se_pudo_comprobar_revisa");
        }
        finally
        {
            Checking = false;
        }
    }

    [RelayCommand]
    private void OpenUpdate()
    {
        if (!string.IsNullOrWhiteSpace(_updateUrl))
        {
            MobileHost.OpenUrl(_updateUrl);
        }
    }

    [RelayCommand]
    private void OpenWebsite()
    {
        MobileHost.OpenUrl(WebsiteUrl);
    }

    [RelayCommand]
    private void OpenKofi()
    {
        MobileHost.OpenUrl(KoFiUrl);
    }

    private static string ReadVersion()
    {
        var informational = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            var plus = informational.IndexOf('+');
            return plus > 0 ? informational[..plus] : informational;
        }

        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v is null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }
}
