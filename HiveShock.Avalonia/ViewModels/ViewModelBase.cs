using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

public abstract class ViewModelBase : ObservableObject, ILanguageAware
{
    private static readonly ConcurrentDictionary<Type, PropertyChangedEventArgs[]> TextProperties = new();

    protected ViewModelBase() => LanguageRefresh.Register(this);

    /// <summary>
    /// Cambió el idioma: se vuelven a leer las propiedades de texto (las que calculan su texto con <see cref="Loc"/>
    /// salen ya traducidas). Solo las de tipo <see cref="string"/>: avisar de todas a la vez haría que un ComboBox
    /// recibiera una lista nueva y devolviera «sin selección» al ViewModel. Las listas y textos de las páginas se
    /// rehacen al volver a crear la vista (<see cref="MainViewModel.OnLanguageChanged"/>). Quien guarda textos ya
    /// armados (estados, avisos) los rehace sobrescribiendo este método.
    /// </summary>
    public virtual void OnLanguageChanged()
    {
        foreach (var args in TextProperties.GetOrAdd(GetType(), static t =>
                 [
                     .. t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                         .Where(p => p.PropertyType == typeof(string) && p.GetIndexParameters().Length == 0)
                         .Select(p => new PropertyChangedEventArgs(p.Name)),
                 ]))
        {
            OnPropertyChanged(args);
        }
    }

    /// <summary>
    /// Asigna el id de efecto elegido en un selector. Los ComboBox con SelectedValue devuelven null cuando se
    /// quedan sin opciones (cambiar de página, lista de efectos nueva): eso no es una decisión del usuario y,
    /// si se aceptara, el guardado automático borraría el comando. Se ignora y se vuelve a pintar el valor real.
    /// «Ninguno» llega como "" y sí se respeta.
    /// </summary>
    protected bool SetEffectId(
        ref string field,
        string? value,
        [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (value is null)
        {
            OnPropertyChanged(name);
            return false;
        }

        return SetProperty(ref field, value, name);
    }
}
