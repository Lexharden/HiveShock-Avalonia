// Compartido por las interfaces de Avalonia (escritorio y móvil): cada proyecto lo incluye como enlace. No se compila en
// Core (que no depende de Avalonia); ver <Compile Remove> en HiveShock.Core.csproj.
using Avalonia;
using Avalonia.Markup.Xaml;

namespace HiveShock.Localization;

/// <summary>
/// Texto traducido en XAML que se actualiza al cambiar de idioma: <c>Text="{i18n:Tr studio.title}"</c>.
/// Los textos con valores (contadores, nombres) se arman en el ViewModel con <see cref="Loc.T(string, object?[])"/>.
/// </summary>
public sealed class TrExtension : MarkupExtension
{
    public TrExtension()
    {
    }

    public TrExtension(string key) => Key = key;

    /// <summary>Clave del texto (p. ej. <c>common.save</c>).</summary>
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        Loc.Instance.Observe(Key).ToBinding();
}
