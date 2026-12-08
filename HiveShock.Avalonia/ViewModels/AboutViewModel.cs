using System.Diagnostics;
using System.Reflection;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Configuration;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

public sealed partial class AboutViewModel : ViewModelBase
{
    public string AppName => ProductInfo.Name;
    public string Developer => ProductInfo.Vendor;
    public string WebsiteUrl => ProductInfo.Website;
    public string KoFiUrl => ProductInfo.KoFiUrl;
    public string SupportUrl => ProductInfo.SupportUrl;
    public string DiscordUrl => "https://discord.gg/QTdQffuZF3";
    public string YouTubeUrl => "https://www.youtube.com/@HiveShock";
    public string InstagramUrl => "https://www.instagram.com/yaafel/";
    public string InstagramHandle => "@yaafel";

    /// <summary>Equipo por categorías (Assets/credits.json). Vacío = la tarjeta no se muestra.</summary>
    public IReadOnlyList<CreditCategory> Team { get; } = Credits.Load();

    public bool HasTeam => Team.Count > 0;
    public string Version { get; } = ReadVersion();

    public string VersionLabel => Loc.T("about.version", Version);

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

    [RelayCommand]
    private void OpenWebsite() => Open(WebsiteUrl);

    [RelayCommand]
    private void OpenKofi() => Open(KoFiUrl);

    [RelayCommand]
    private void OpenSupport() => Open(SupportUrl);

    [RelayCommand]
    private void OpenDiscord() => Open(DiscordUrl);

    [RelayCommand]
    private void OpenYouTube() => Open(YouTubeUrl);

    [RelayCommand]
    private void OpenInstagram() => Open(InstagramUrl);

    private static void Open(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true,
            });
        }
        catch
        {
            // ignore
        }
    }
}
