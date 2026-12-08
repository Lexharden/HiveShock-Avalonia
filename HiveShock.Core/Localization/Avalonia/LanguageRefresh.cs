// Compartido por las interfaces de Avalonia (escritorio y móvil): cada proyecto lo incluye como enlace.
using Avalonia;
using Avalonia.Threading;

namespace HiveShock.Localization;

/// <summary>Algo de la interfaz que rehace sus textos al cambiar de idioma (ViewModels con textos calculados).</summary>
public interface ILanguageAware
{
    void OnLanguageChanged();
}

/// <summary>
/// Avisa a los <see cref="ILanguageAware"/> vivos cuando cambia el idioma, en el hilo de la interfaz. Guarda
/// referencias débiles: las filas de una lista que se descartan no quedan retenidas.
/// </summary>
public static class LanguageRefresh
{
    private static readonly object Gate = new();
    private static readonly List<WeakReference<ILanguageAware>> Targets = [];

    static LanguageRefresh()
    {
        Loc.Instance.LanguageChanged += (_, _) =>
        {
            if (Dispatcher.UIThread.CheckAccess())
            {
                RefreshAll();
            }
            else
            {
                Dispatcher.UIThread.Post(RefreshAll);
            }
        };
    }

    public static void Register(ILanguageAware target)
    {
        lock (Gate)
        {
            if (Targets.Count > 256 && Targets.Count % 256 == 0)
            {
                Targets.RemoveAll(w => !w.TryGetTarget(out _));
            }

            Targets.Add(new WeakReference<ILanguageAware>(target));
        }
    }

    private static void RefreshAll()
    {
        List<ILanguageAware> alive = [];
        lock (Gate)
        {
            Targets.RemoveAll(w =>
            {
                if (w.TryGetTarget(out var t))
                {
                    alive.Add(t);
                    return false;
                }

                return true;
            });
        }

        foreach (var target in alive)
        {
            target.OnLanguageChanged();
        }
    }

    /// <summary>Enlaza una propiedad de un control creado por código a un texto traducido que sigue al idioma.</summary>
    public static T Tr<T>(this T control, AvaloniaProperty property, string key) where T : AvaloniaObject
    {
        control.Bind(property, Loc.Instance.Observe(key).ToBinding());
        return control;
    }
}

/// <summary>
/// Opción de una lista (ComboBox, chips) con etiqueta traducida que se actualiza sola al cambiar de idioma. La
/// instancia no cambia, así que la selección del usuario no se pierde.
/// </summary>
public sealed class LocalizedOption : System.ComponentModel.INotifyPropertyChanged, ILanguageAware
{
    private static readonly System.ComponentModel.PropertyChangedEventArgs LabelChanged = new(nameof(Label));

    public LocalizedOption(string id, string labelKey)
    {
        Id = id;
        LabelKey = labelKey;
        LanguageRefresh.Register(this);
    }

    public string Id { get; }

    public string LabelKey { get; }

    public string Label => Loc.T(LabelKey);

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    public void OnLanguageChanged() => PropertyChanged?.Invoke(this, LabelChanged);

    public override string ToString() => Label;
}
