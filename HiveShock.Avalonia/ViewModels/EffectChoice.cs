using CommunityToolkit.Mvvm.ComponentModel;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>Un efecto en los selectores. El nombre se puede rehacer al cambiar de idioma sin cambiar el objeto.</summary>
public sealed partial class EffectChoice(string id, string display) : ObservableObject
{
    public string Id { get; } = id;

    [ObservableProperty] private string _display = display;
}
