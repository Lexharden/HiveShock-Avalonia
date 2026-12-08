using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using HiveShock.Configuration;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

public sealed partial class ProfileLabelRow : ObservableObject
{
    public ProfileLabelRow(EditableLabel model)
    {
        Model = model;
        _key = model.Key;
        _value = model.Value;
    }

    public EditableLabel Model { get; }

    [ObservableProperty] private string _key = "";
    [ObservableProperty] private string _value = "";

    partial void OnKeyChanged(string value) => Model.Key = value;
    partial void OnValueChanged(string value) => Model.Value = value;
}

public sealed partial class ProfileEffectPropertyRow : ObservableObject
{
    /// <summary>Los tipos en el idioma de la app (el desplegable trabaja con el texto).</summary>
    public static string[] KindOptions => [Loc.T("value_kind.text"), Loc.T("value_kind.number"), Loc.T("value_kind.bool")];

    public ProfileEffectPropertyRow(EditableEffectProperty model)
    {
        Model = model;
        _key = model.Key;
        _value = model.Value;
        _kindText = KindToText(model.Kind);
    }

    public EditableEffectProperty Model { get; }

    [ObservableProperty] private string _key = "";
    [ObservableProperty] private string _value = "";
    [ObservableProperty] private string _kindText = "";

    partial void OnKeyChanged(string value) => Model.Key = value;
    partial void OnValueChanged(string value) => Model.Value = value;
    partial void OnKindTextChanged(string value) => Model.Kind = TextToKind(value);

    private static string KindToText(EditableValueKind kind) => kind switch
    {
        EditableValueKind.Number => Loc.T("value_kind.number"),
        EditableValueKind.Bool => Loc.T("value_kind.bool"),
        _ => Loc.T("value_kind.text"),
    };

    // En cualquier idioma: el texto elegido puede venir de antes de cambiar el idioma.
    internal static EditableValueKind TextToKind(string text) =>
        Loc.IsTextOf(text, "value_kind.number") ? EditableValueKind.Number
        : Loc.IsTextOf(text, "value_kind.bool") ? EditableValueKind.Bool
        : EditableValueKind.Text;
}

public sealed partial class ProfileEffectRow : ObservableObject
{
    public ProfileEffectRow(EditableEffect model)
    {
        Model = model;
        _id = model.Id;
    }

    public EditableEffect Model { get; }

    [ObservableProperty] private string _id = "";
    [ObservableProperty] private bool _isEnemy;
    [ObservableProperty] private bool _isSingleton;

    public ObservableCollection<ProfileEffectPropertyRow> Properties { get; } = [];

    partial void OnIdChanged(string value) => Model.Id = value;
}
