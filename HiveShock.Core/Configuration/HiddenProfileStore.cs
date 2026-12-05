namespace HiveShock.Configuration;

/// <summary>Contenido de <c>hidden-profiles.json</c>: ids de los perfiles del catálogo que el usuario quitó de la lista.</summary>
public sealed class HiddenProfilesFile
{
    public List<string> Ids { get; set; } = [];
}

/// <summary>
/// Perfiles del catálogo que el usuario no quiere ver. Los del catálogo viven junto al programa y vuelven con cada
/// actualización, así que no se borran: se ocultan, y se pueden volver a mostrar. Se guarda en la carpeta de datos
/// del usuario (<see cref="UserDataStore"/>), que ninguna actualización toca. Los perfiles propios no se ocultan: se
/// borran (<see cref="CustomProfileStore.Delete"/>).
/// </summary>
public static class HiddenProfileStore
{
    public const string FileName = "hidden-profiles.json";

    public static IReadOnlySet<string> Load() =>
        new HashSet<string>(
            UserDataStore.Load<HiddenProfilesFile>(FileName)?.Ids.Where(id => !string.IsNullOrWhiteSpace(id)) ?? [],
            StringComparer.OrdinalIgnoreCase);

    public static void Save(IEnumerable<string> ids) =>
        UserDataStore.Save(FileName, new HiddenProfilesFile
        {
            Ids = ids.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList(),
        });

    /// <summary>
    /// Los perfiles que se muestran. El activo siempre está, aunque figure como oculto: la lista nunca se queda sin
    /// el perfil con el que se está trabajando.
    /// </summary>
    public static IReadOnlyList<LoadedGameProfile> Visible(
        IEnumerable<LoadedGameProfile> profiles, IReadOnlySet<string> hidden, string? activeId = null) =>
        profiles.Where(p => !IsHidden(p, hidden) || SameId(p.Id, activeId)).ToList();

    /// <summary>Los perfiles del catálogo ocultos, para poder volver a mostrarlos.</summary>
    public static IReadOnlyList<LoadedGameProfile> Hidden(IEnumerable<LoadedGameProfile> profiles, IReadOnlySet<string> hidden) =>
        profiles.Where(p => IsHidden(p, hidden)).ToList();

    /// <summary>
    /// Lanza si <paramref name="target"/> no se puede ocultar: un perfil propio (se borra, no se oculta) o el último
    /// que queda a la vista.
    /// </summary>
    public static void EnsureCanHide(LoadedGameProfile target, IReadOnlyList<LoadedGameProfile> visible)
    {
        if (target.IsCustom)
        {
            throw new InvalidOperationException("Los perfiles propios no se ocultan: se borran.");
        }

        if (!visible.Any(p => !SameId(p.Id, target.Id)))
        {
            throw new InvalidOperationException("Es el único perfil que queda en la lista: no se puede ocultar.");
        }
    }

    /// <summary>
    /// A qué perfil pasar cuando el activo se oculta o se borra: el primero del catálogo que siga a la vista y, si no
    /// hay, cualquier otro visible. Null si no queda ninguno.
    /// </summary>
    public static LoadedGameProfile? Fallback(IReadOnlyList<LoadedGameProfile> visible, string leavingId) =>
        visible.FirstOrDefault(p => !p.IsCustom && !SameId(p.Id, leavingId))
        ?? visible.FirstOrDefault(p => !SameId(p.Id, leavingId));

    private static bool IsHidden(LoadedGameProfile profile, IReadOnlySet<string> hidden) =>
        !profile.IsCustom && hidden.Contains(profile.Id);

    private static bool SameId(string a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
