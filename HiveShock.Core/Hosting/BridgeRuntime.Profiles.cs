using HiveShock.Configuration;
using HiveShock.Input;
using HiveShock.Logging;
using HiveShock.Platform;
using HiveShock.Localization;

namespace HiveShock.Hosting;

/// <summary>Perfiles: cambiar, crear, borrar, ocultar y recargar efectos y regalos del activo.</summary>
public sealed partial class BridgeRuntime
{
    /// <summary>Cambia de perfil. Debe estar detenido el host.</summary>
    public void SwitchProfile(string profileId)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException(Loc.T("error.stop_before_profile_change"));
        }

        var profile = ProfileStore.LoadById(profileId);
        ProfileStore.SaveActiveId(profile.Id);
        ApplyProfileToOptions(Options, profile, forcePortsFromProfile: true);

        var effects = LoadEffects(profile, _library);
        var gifts = new GiftConfigStore(effects);
        gifts.Reload(profile.GiftsPath);

        _profile = profile;
        _effects = effects;
        _gifts = gifts;
        Options.ProfileId = profile.Id;
        Goals.ResetAll();
        Goals.ApplyDefinitions(_gifts.Snapshot.Goals);

        ApplyHotkeys();
        BridgeLog.Info($"Perfil cambiado: {profile.DisplayName} ({profile.Id}) → {Options.GameHost}:{Options.GamePort}", Activity.Of(Activity.ProfileChanged, profile.DisplayName));
        ProfileChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Los perfiles de la lista: todos menos los del catálogo que el usuario ocultó (el activo siempre está).</summary>
    public IReadOnlyList<LoadedGameProfile> ListProfiles() =>
        HiddenProfileStore.Visible(ProfileStore.ListProfiles(), HiddenProfileStore.Load(), _profile.Id);

    /// <summary>Perfiles del catálogo ocultos por el usuario.</summary>
    public IReadOnlyList<LoadedGameProfile> ListHiddenProfiles() =>
        HiddenProfileStore.Hidden(ProfileStore.ListProfiles(), HiddenProfileStore.Load());

    /// <summary>Crea un perfil propio (sin cambiar al actual). «Copia» parte del perfil activo.</summary>
    public LoadedGameProfile CreateProfile(string name, ProfileTemplate template)
    {
        var starterMacro = template == ProfileTemplate.Starter ? EnsureStarterMacro() : null;
        return CustomProfileStore.Create(name, template, template == ProfileTemplate.CopyOf ? _profile : null, starterMacro);
    }

    /// <summary>Quita un perfil propio. Si es el activo pasa antes a otro. Con el puente detenido.</summary>
    public void DeleteProfile(string profileId)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException(Loc.T("error.stop_before_profile_delete"));
        }

        var target = ProfileStore.LoadById(profileId);
        if (!target.IsCustom)
        {
            throw new InvalidOperationException(Loc.T("error.profile_delete_own_only"));
        }

        LeaveIfActive(target);
        CustomProfileStore.Delete(target);
        BridgeLog.Info($"Perfil propio quitado: {target.DisplayName} (queda en profiles-deleted por si fue un error)");
    }

    /// <summary>
    /// Quita de la lista un perfil del catálogo (no se borra: vuelve con <see cref="ShowProfile"/>). Si es el activo
    /// pasa antes a otro. Con el puente detenido.
    /// </summary>
    public void HideProfile(string profileId)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException(Loc.T("error.stop_before_profile_hide"));
        }

        var target = ProfileStore.LoadById(profileId);
        var hidden = HiddenProfileStore.Load();
        HiddenProfileStore.EnsureCanHide(target, HiddenProfileStore.Visible(ProfileStore.ListProfiles(), hidden));

        LeaveIfActive(target);
        HiddenProfileStore.Save(hidden.Append(target.Id));
        BridgeLog.Info($"Perfil oculto: {target.DisplayName} (se puede volver a mostrar)");
    }

    /// <summary>Vuelve a mostrar un perfil del catálogo que estaba oculto.</summary>
    public void ShowProfile(string profileId)
    {
        var hidden = HiddenProfileStore.Load();
        if (!hidden.Contains(profileId))
        {
            return;
        }

        HiddenProfileStore.Save(hidden.Where(id => !string.Equals(id, profileId, StringComparison.OrdinalIgnoreCase)));
        BridgeLog.Info($"Perfil visible de nuevo: {profileId}");
    }

    /// <summary>El perfil activo se va de la lista: antes se cambia a otro que siga a la vista.</summary>
    private void LeaveIfActive(LoadedGameProfile target)
    {
        if (!string.Equals(target.Id, _profile.Id, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var visible = HiddenProfileStore.Visible(ProfileStore.ListProfiles(), HiddenProfileStore.Load());
        var fallback = HiddenProfileStore.Fallback(visible, target.Id)
                       ?? throw new InvalidOperationException(Loc.T("error.no_other_profile"));
        SwitchProfile(fallback.Id);
    }

    /// <summary>Macro de ejemplo para la plantilla básica: reutiliza la primera que exista o crea una.</summary>
    private string EnsureStarterMacro()
    {
        var existing = _library.Macros.OrderBy(m => m.Label, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        if (existing != null)
        {
            return existing.Id;
        }

        var sample = new KeyMacro
        {
            Id = "teclas_1",
            Label = "Pulsar Espacio",
            Steps = [new KeyStep { Key = "Space" }],
        };
        SaveMacroLibrary([sample], _library.Window);
        return sample.Id;
    }

    private static EffectCatalog LoadEffects(LoadedGameProfile profile, MacroLibrary library)
    {
        var catalog = EffectCatalog.Load(profile.EffectsPath, profile.Info, new KeyMacroCatalog(library.Macros));
        catalog.SetSystemEffects(SystemEffectIds.Supported(PowerControlFactory.Create()));
        return catalog;
    }

    /// <summary>Se releyeron las reglas del perfil (guardar regalos, eventos o Twitch). Puede llegar desde cualquier hilo.</summary>
    public event EventHandler? RulesChanged;

    /// <summary>Tabla de efectos de Twitch del perfil activo: qué hace cada tramo de bits y cada recompensa.</summary>
    public IReadOnlyList<HiveShock.Overlays.TwitchMenuItem> TwitchMenu() =>
        HiveShock.Overlays.TwitchEffectMenu.Build(_gifts.Snapshot, _effects);

    public void ReloadGifts()
    {
        _gifts.Reload(GiftsPath);
        // Una recompensa que gana o pierde su efecto se reactiva o se pausa en Twitch al momento.
        if (IsRunning)
        {
            SyncTwitchRewards();
        }

        Goals.ApplyDefinitions(_gifts.Snapshot.Goals);
        RulesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Crea de nuevo el catálogo de efectos y los regalos. Solo con el puente detenido: el host en marcha guarda
    /// las instancias con las que arrancó y seguiría usándolas, así que habría dos versiones distintas a la vez.
    /// </summary>
    public void ReloadEffectsAndGifts()
    {
        if (IsRunning)
        {
            throw new InvalidOperationException(Loc.T("error.stop_before_reload"));
        }

        _effects = LoadEffects(_profile, _library);
        _gifts = new GiftConfigStore(_effects);
        _gifts.Reload(GiftsPath);
        Goals.ApplyDefinitions(_gifts.Snapshot.Goals);
        ProfileChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Relee profile.json del perfil activo tras editarlo (sin cambiar de perfil).</summary>
    public void ReloadProfileMeta()
    {
        if (IsRunning)
        {
            throw new InvalidOperationException(Loc.T("error.stop_before_profile_edit"));
        }

        _profile = ProfileStore.LoadFromDirectory(_profile.Directory);
        ReloadEffectsAndGifts();
    }

    public void ReloadCatalog() => Catalog.Load();
}
