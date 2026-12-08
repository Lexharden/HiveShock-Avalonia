using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Localization;
using HiveShock.Mobile.Services;

namespace HiveShock.Mobile.ViewModels;

/// <summary>Idioma de la interfaz: elegirlo la primera vez, cambiarlo en Ajustes y rehacer los textos al momento.</summary>
public sealed partial class MainViewModel
{
    /// <summary>Primera vez: la pantalla de elegir idioma tapa la app hasta que se elige uno.</summary>
    [ObservableProperty] private bool _showLanguagePicker = MobileLanguage.FirstRun;

    /// <summary>Idiomas disponibles (Ajustes → Idioma y la pantalla de la primera vez).</summary>
    public IReadOnlyList<LanguageInfo> LanguageOptions => Languages.All;

    /// <summary>El idioma activo. Cambiarlo traduce la app al momento y lo recuerda.</summary>
    public LanguageInfo SelectedLanguage
    {
        get => Loc.Instance.Language;
        set
        {
            if (value != null && !ReferenceEquals(value, Loc.Instance.Language))
            {
                LanguageStore.Choose(value);
            }
        }
    }

    /// <summary>Elección en la pantalla de la primera vez: se aplica, se recuerda y se cierra la pantalla.</summary>
    [RelayCommand]
    private void ChooseLanguage(LanguageInfo? language)
    {
        LanguageStore.Choose(language ?? Loc.Instance.Language);
        ShowLanguagePicker = false;
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(Relocalize);

    /// <summary>
    /// Los textos de la vista (<c>{i18n:Tr}</c>) cambian solos; aquí se rehacen los que arman los ViewModels: estado,
    /// «Sin efecto» / «Ninguno», resúmenes de las filas, tarjetas de overlays y la notificación del directo.
    /// </summary>
    private void Relocalize()
    {
        RefreshStatus();
        RefreshTwitchAccount();
        RefreshProfiles();

        // Nombres de los efectos (los del perfil se traducen): en su sitio, para no perder lo elegido en los selectores.
        foreach (var effect in Effects)
        {
            effect.Display = Runtime.Effects.Describe(effect.Id);
        }

        Gifts.Relocalize();
        Events.Relocalize();
        About.Relocalize();
        Moderation.Relocalize();
        _overlays?.Relocalize();
        if (Runtime.IsRunning)
        {
            MobileHost.UpdateLiveNotification(NotificationState());
        }

        OnPropertyChanged(string.Empty);
    }
}
