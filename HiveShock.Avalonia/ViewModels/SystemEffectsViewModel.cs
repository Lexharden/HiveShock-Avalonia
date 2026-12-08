using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Hosting;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>Efectos del sistema (hoy: reiniciar el equipo). Armado por sesión, con cuenta atrás visible y cancelable.</summary>
public sealed partial class SystemEffectsViewModel : ViewModelBase
{
    private static string ConfirmWord => Loc.T("restart.confirm_word");

    private readonly MainViewModel _shell;
    private readonly SystemEffectService _service;
    private bool _loading;

    public SystemEffectsViewModel(MainViewModel shell)
    {
        _shell = shell;
        _service = shell.Runtime.SystemEffects;
        _service.Changed += () => Dispatcher.UIThread.Post(Refresh);
        _loading = true;
        CountdownText = _service.Settings.ClampedCountdown.ToString(CultureInfo.InvariantCulture);
        Force = _service.Settings.Force;
        _loading = false;
        Refresh();
    }

    [ObservableProperty] private string _countdownText = "";
    [ObservableProperty] private bool _force;
    [ObservableProperty] private string _message = "";

    public bool IsSupported => _service.IsSupported;

    public bool Armed => _service.Armed;

    public bool IsCounting => _service.IsCountingDown;

    public string ArmLabel => Armed ? Loc.T("restart.disarm") : Loc.T("restart.arm");

    public string StatusText => IsCounting
        ? Loc.T("restart.counting", _service.SecondsLeft, _service.TriggeredBy ?? Loc.T("restart.someone"))
        : Armed
            ? Loc.T("restart.armed_status")
            : Loc.T("restart.disarmed_status");

    public string BannerText =>
        Loc.T("restart.banner", _service.SecondsLeft, _service.TriggeredBy ?? Loc.T("restart.someone"), SystemEffectService.CancelHotkey);

    partial void OnCountdownTextChanged(string value) => SaveSettings();

    partial void OnForceChanged(bool value) => SaveSettings();

    private void SaveSettings()
    {
        if (_loading)
        {
            return;
        }

        if (int.TryParse(CountdownText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds))
        {
            _service.Configure(seconds, Force);
        }
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(Armed));
        OnPropertyChanged(nameof(IsCounting));
        OnPropertyChanged(nameof(ArmLabel));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(BannerText));
    }

    [RelayCommand]
    private async Task ToggleArmAsync()
    {
        if (Armed)
        {
            _service.SetArmed(false);
            Message = "";
            return;
        }

        var seconds = _service.Settings.ClampedCountdown;
        var confirmed = await _shell.Dialogs.ConfirmTypedAsync(
            Loc.T("restart.arm_title"),
            Loc.T(Force ? "restart.arm_confirm_force" : "restart.arm_confirm", seconds, ConfirmWord),
            ConfirmWord);
        if (!confirmed)
        {
            return;
        }

        _service.SetArmed(true);
        Message = _shell.Gifts.EnsureRestartGift();
    }

    [RelayCommand]
    private void Preview()
    {
        Message = _service.Trigger(SystemEffectIds.RestartPc, Loc.T("restart.you"), Loc.T("restart.test"), preview: true)
            ? Loc.T("restart.preview_started")
            : Loc.T("restart.preview_failed");
    }

    [RelayCommand]
    private void CancelRestart() => _service.Cancel("cancelado desde HiveShock");
}
