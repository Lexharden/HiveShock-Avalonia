using System.Globalization;
using Avalonia.Data.Converters;
using HiveShock.Configuration;
using HiveShock.Localization;

namespace HiveShock.Avalonia.Converters;

/// <summary>Etiqueta en español para el tipo de una propiedad de efecto en el ComboBox.</summary>
public sealed class EditableValueKindLabelConverter : IValueConverter
{
    public static readonly EditableValueKindLabelConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value switch
        {
            EditableValueKind.Number => Loc.T("value_kind.number"),
            EditableValueKind.Bool => Loc.T("value_kind.bool"),
            _ => Loc.T("value_kind.text"),
        };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value as string is var text && Loc.IsTextOf(text, "value_kind.number") ? EditableValueKind.Number
        : Loc.IsTextOf(text, "value_kind.bool") ? EditableValueKind.Bool
        : EditableValueKind.Text;
}
