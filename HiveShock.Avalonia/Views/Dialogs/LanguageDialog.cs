using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using HiveShock.Localization;

namespace HiveShock.Avalonia.Views.Dialogs;

/// <summary>
/// Elegir el idioma de HiveShock. La primera vez sale antes que la ventana principal, con el idioma del sistema
/// marcado; al pulsar uno la propia ventana ya se ve en ese idioma. Cerrarla sin elegir deja el marcado.
/// </summary>
public sealed class LanguageDialog : Window
{
    private readonly List<RadioButton> _options = [];

    /// <summary>El idioma con el que se cerró (el marcado, aunque se cierre con la X).</summary>
    public LanguageInfo Selected { get; private set; }

    /// <param name="firstRun">Primera vez: sin barra de tareas oculta ni «Cancelar», y centrada en pantalla.</param>
    public LanguageDialog(LanguageInfo initial, bool firstRun)
    {
        Selected = initial;
        Width = 420;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = firstRun ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        ShowInTaskbar = firstRun;
        this.Tr(TitleProperty, "language.window_title");

        var root = new StackPanel { Margin = new Thickness(24), Spacing = 0 };

        if (firstRun)
        {
            try
            {
                using var logo = AssetLoader.Open(new Uri("avares://HiveShock/Assets/app.png"));
                Icon = new WindowIcon(logo);
                using var logo2 = AssetLoader.Open(new Uri("avares://HiveShock/Assets/app.png"));
                root.Children.Add(new Image
                {
                    Source = new Bitmap(logo2),
                    Width = 56,
                    Height = 56,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 14),
                });
            }
            catch (Exception)
            {
                // sin logo no pasa nada
            }
        }

        root.Children.Add(new TextBlock
        {
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 6),
        }.Tr(TextBlock.TextProperty, firstRun ? "language.welcome" : "language.title"));
        root.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.75,
            Margin = new Thickness(0, 0, 0, 16),
        }.Tr(TextBlock.TextProperty, "language.prompt"));

        var list = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 0, 12) };
        foreach (var language in Languages.All)
        {
            var option = new RadioButton
            {
                GroupName = "hiveshock-language",
                Content = language.NativeName,
                Tag = language,
                IsChecked = ReferenceEquals(language, initial),
                FontSize = 15,
                Padding = new Thickness(8, 6),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            option.IsCheckedChanged += (_, _) =>
            {
                if (option.IsChecked == true && option.Tag is LanguageInfo picked)
                {
                    Selected = picked;
                    // Vista previa: la ventana (y lo que haya detrás) cambia al momento.
                    Loc.Instance.SetLanguage(picked.Code);
                }
            };
            _options.Add(option);
            list.Children.Add(option);
        }

        root.Children.Add(list);
        root.Children.Add(new TextBlock
        {
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.6,
            Margin = new Thickness(0, 0, 0, 18),
        }.Tr(TextBlock.TextProperty, "language.change_later"));

        var ok = new Button { Classes = { "primary" }, IsDefault = true, MinWidth = 110, HorizontalAlignment = HorizontalAlignment.Right };
        ok.Tr(ContentProperty, firstRun ? "language.continue" : "common.aceptar");
        ok.Click += (_, _) => Close(true);
        root.Children.Add(ok);
        Content = root;

        Opened += (_, _) =>
        {
            Activate();
            (_options.FirstOrDefault(o => o.IsChecked == true) ?? ok).Focus();
        };
    }
}
