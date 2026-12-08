using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Configuration;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>Lo que se puede hacer con una tarjeta de perfil desde su menú contextual.</summary>
public interface IProfileCardActions
{
    Task DeleteCardAsync(ProfileCardViewModel card);
    void HideCard(ProfileCardViewModel card);
    void ShowCard(ProfileCardViewModel card);
}

public sealed partial class ProfileCardViewModel : ObservableObject
{
    private readonly IProfileCardActions _actions;

    public ProfileCardViewModel(LoadedGameProfile profile, bool selected, bool hidden, IProfileCardActions actions)
    {
        _actions = actions;
        Id = profile.Id;
        Title = profile.ShortDisplayName;
        DisplayName = profile.DisplayName;
        _subtitle = string.IsNullOrWhiteSpace(profile.Info.Description)
            ? profile.Info.HelpNotes
            : profile.Info.Description;
        _isSelected = selected;
        IsCustom = profile.IsCustom;
        IsHidden = hidden;
    }

    /// <summary>Perfil propio del usuario (no del catálogo de juegos).</summary>
    public bool IsCustom { get; }

    /// <summary>Perfil del catálogo que el usuario quitó de la lista; solo se ve con «Ver ocultos».</summary>
    public bool IsHidden { get; }

    public string Id { get; }
    public string Title { get; }
    public string DisplayName { get; }
    private readonly string _subtitle;

    /// <summary>Descripción del perfil en el idioma de la app (si es la de fábrica).</summary>
    public string Subtitle => GameText.Translate(_subtitle);

    /// <summary>Los propios se borran; los del catálogo vuelven con cada actualización, así que se ocultan.</summary>
    public bool CanDelete => IsCustom;
    public bool CanHide => !IsCustom && !IsHidden;
    public bool CanShow => IsHidden;

    /// <summary>Los ocultos se ven atenuados cuando se muestran con «Ver ocultos».</summary>
    public double CardOpacity => IsHidden ? 0.55 : 1.0;

    [ObservableProperty] private bool _isSelected;

    [RelayCommand]
    private Task DeleteAsync() => _actions.DeleteCardAsync(this);

    [RelayCommand]
    private void Hide() => _actions.HideCard(this);

    [RelayCommand]
    private void Show() => _actions.ShowCard(this);
}
