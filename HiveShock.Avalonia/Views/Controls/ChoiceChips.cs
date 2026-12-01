using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using HiveShock.Avalonia.ViewModels;

namespace HiveShock.Avalonia.Views.Controls;

/// <summary>Opciones de un <see cref="ChoiceGroup"/> como chips (RadioButton.chip) en una fila que salta de línea.</summary>
public sealed class ChoiceChips : ItemsControl
{
    // Sin esto la subclase no recibe la plantilla de ItemsControl y no dibuja nada.
    protected override Type StyleKeyOverride => typeof(ItemsControl);

    public ChoiceChips()
    {
        ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel());
        ItemTemplate = new FuncDataTemplate<ChoiceOption>((_, _) =>
        {
            // Sin GroupName: cada chip vive en su propio contenedor y la exclusión la lleva el ChoiceGroup.
            var chip = new RadioButton { Classes = { "chip" } };
            chip.Bind(ContentControl.ContentProperty, new Binding(nameof(ChoiceOption.Label)));
            chip.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(ChoiceOption.IsSelected)) { Mode = BindingMode.OneWay });
            chip.Bind(Button.CommandProperty, new Binding(nameof(ChoiceOption.PickCommand)));
            chip.Bind(ToolTip.TipProperty, new Binding(nameof(ChoiceOption.Tip)));
            return chip;
        });
    }
}

/// <summary>Opciones de color de un <see cref="ChoiceGroup"/> como muestras redondas con su nombre debajo.</summary>
public sealed class ChoiceSwatches : ItemsControl
{
    // Sin esto la subclase no recibe la plantilla de ItemsControl y no dibuja nada.
    protected override Type StyleKeyOverride => typeof(ItemsControl);

    public ChoiceSwatches()
    {
        ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel { ItemSpacing = 12, LineSpacing = 8 });
        ItemTemplate = new FuncDataTemplate<ChoiceOption>((_, _) =>
        {
            var button = new Button { Classes = { "swatch" }, HorizontalAlignment = HorizontalAlignment.Center };
            button.Bind(BackgroundProperty, new Binding(nameof(ChoiceOption.Swatch)));
            button.Bind(Button.CommandProperty, new Binding(nameof(ChoiceOption.PickCommand)));
            button.BindClass("selected", new Binding(nameof(ChoiceOption.IsSelected)), null!);

            var label = new TextBlock { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center };
            label.Bind(TextBlock.TextProperty, new Binding(nameof(ChoiceOption.Label)));
            label.Bind(TextBlock.ForegroundProperty, label.GetResourceObservable("MutedBrush"));

            var panel = new StackPanel { Spacing = 4 };
            panel.Children.Add(button);
            panel.Children.Add(label);
            return panel;
        });
    }
}
