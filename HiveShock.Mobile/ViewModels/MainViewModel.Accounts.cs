using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Live;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

/// <summary>Cuentas: usuario de TikTok y sesión de Twitch (con código de dispositivo).</summary>
public sealed partial class MainViewModel
{
    private CancellationTokenSource? _twitchCts;

    [ObservableProperty] private string _tikTokUser = "";
    [ObservableProperty] private bool _tikTokEnabled = true;
    [ObservableProperty] private bool _twitchEnabled = true;
    [ObservableProperty] private string _twitchAccount = Loc.T("mobile.ui.sin_cuenta");
    [ObservableProperty] private bool _twitchCodeVisible;
    [ObservableProperty] private string _twitchDeviceCode = "";
    [ObservableProperty] private string _twitchDeviceHint = "";

    public bool HasTwitchAccount => !string.IsNullOrWhiteSpace(Runtime.Options.TwitchUserLogin);

    partial void OnTikTokUserChanged(string value)
    {
        OnPropertyChanged(nameof(TikTokChip));
        OnPropertyChanged(nameof(NeedsSetup));
    }

    partial void OnTikTokEnabledChanged(bool value)
    {
        if (!Runtime.IsRunning)
        {
            TryRun(() => Runtime.SetTikTokEnabled(value));
        }

        OnPropertyChanged(nameof(TikTokChip));
        OnPropertyChanged(nameof(NeedsSetup));
    }

    partial void OnTwitchEnabledChanged(bool value)
    {
        if (!Runtime.IsRunning)
        {
            TryRun(() => Runtime.SetTwitchEnabled(value));
        }

        OnPropertyChanged(nameof(TwitchChip));
        OnPropertyChanged(nameof(NeedsSetup));
    }

    /// <summary>Guarda el usuario de TikTok al salir del campo (y siempre al conectar).</summary>
    [RelayCommand]
    private void SaveTikTokUser()
    {
        var user = TikTokUser.Trim().TrimStart('@');
        if (user.Length == 0 || Runtime.IsRunning)
        {
            return;
        }

        TryRun(() =>
        {
            Runtime.SaveChannel(user);
            TikTokUser = Runtime.Options.TikTokUniqueId;
            Toast(Loc.T("mobile.ui.tiktok_user_set", TikTokUser));
        });
    }

    [RelayCommand]
    private async Task ConnectTwitchAsync()
    {
        _twitchCts?.Cancel();
        _twitchCts = new CancellationTokenSource();
        var ct = _twitchCts.Token;
        try
        {
            var progress = new Progress<TwitchDeviceStart>(start =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    TwitchDeviceCode = start.UserCode;
                    TwitchDeviceHint = start.VerificationUri;
                    TwitchCodeVisible = true;
                    MobileHost.OpenUrl(start.VerificationUri);
                });
            });
            await Runtime.LoginTwitchAsync(progress, ct).ConfigureAwait(true);
            TwitchCodeVisible = false;
            RefreshTwitchAccount();
            Toast(Loc.T("mobile.ui.twitch_connected", Runtime.Options.TwitchUserLogin));
        }
        catch (OperationCanceledException)
        {
            TwitchCodeVisible = false;
        }
        catch (Exception ex)
        {
            TwitchCodeVisible = false;
            Toast(ex.Message, error: true);
        }
    }

    [RelayCommand]
    private void DisconnectTwitch()
    {
        Runtime.LogoutTwitch();
        RefreshTwitchAccount();
        Toast(Loc.T("mobile.ui.sesion_de_twitch_cerrada"));
    }

    [RelayCommand]
    private void OpenTwitchUrl()
    {
        if (!string.IsNullOrWhiteSpace(TwitchDeviceHint))
        {
            MobileHost.OpenUrl(TwitchDeviceHint);
        }
    }

    [RelayCommand]
    private void CopyTwitchCode()
    {
        if (string.IsNullOrWhiteSpace(TwitchDeviceCode))
        {
            return;
        }

        MobileHost.CopyText(TwitchDeviceCode);
        Toast(Loc.T("mobile.ui.codigo_copiado"));
    }

    [RelayCommand]
    private void CancelTwitch()
    {
        _twitchCts?.Cancel();
        TwitchCodeVisible = false;
    }

    private void RefreshTwitchAccount()
    {
        TwitchAccount = HasTwitchAccount ? $"@{Runtime.Options.TwitchUserLogin}" : Loc.T("mobile.ui.sin_cuenta");
        OnPropertyChanged(nameof(HasTwitchAccount));
        OnPropertyChanged(nameof(TwitchChip));
        OnPropertyChanged(nameof(NeedsSetup));
    }

    private void TryRun(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Toast(ex.Message, error: true);
        }
    }
}
