using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using HiveShock.Configuration;
using HiveShock.Localization;

namespace HiveShock.Avalonia.Views.Dialogs;

/// <summary>Pide el nombre y el punto de partida de un perfil propio nuevo.</summary>
public sealed class NewProfileDialog : Window
{
    public string ProfileName { get; private set; } = "";

    public ProfileTemplate StartingPoint { get; private set; } = ProfileTemplate.Blank;

    public NewProfileDialog(string currentProfileName)
    {
        Title = Loc.T("new_profile.title");
        Width = 460;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        CanResize = false;
        ShowInTaskbar = false;

        var nameBox = new TextBox
        {
            PlaceholderText = Loc.T("new_profile.placeholder"),
            MaxLength = CustomProfileStore.MaxNameLength,
            Margin = new Thickness(0, 0, 0, 14),
        };
        var blank = Option(Loc.T("new_profile.blank"), Loc.T("new_profile.blank_desc"), ProfileTemplate.Blank, isChecked: true);
        var starter = Option(Loc.T("new_profile.starter"), Loc.T("new_profile.starter_desc", CustomProfileStore.StarterWord), ProfileTemplate.Starter);
        var copy = Option(Loc.T("new_profile.copy"), Loc.T("new_profile.copy_desc", currentProfileName), ProfileTemplate.CopyOf);

        var root = new StackPanel { Margin = new Thickness(22) };
        root.Children.Add(new TextBlock
        {
            Text = Loc.T("new_profile.heading"),
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 0, 0, 4),
        });
        root.Children.Add(new TextBlock
        {
            Text = Loc.T("new_profile.hint"),
            FontSize = 12,
            Opacity = 0.75,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 14),
        });
        root.Children.Add(new TextBlock { Text = Loc.T("common.nombre"), FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        root.Children.Add(nameBox);
        root.Children.Add(new TextBlock { Text = Loc.T("new_profile.start_from"), FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
        root.Children.Add(blank);
        root.Children.Add(starter);
        root.Children.Add(copy);

        var buttons = new StackPanel
        {
            Classes = { "bar" },
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 16, 0, 0),
        };
        var cancel = new Button { Content = Loc.T("common.cancel"), Classes = { "secondary" }, IsCancel = true };
        cancel.Click += (_, _) => Close(false);
        var ok = new Button { Content = Loc.T("common.create"), Classes = { "primary" }, IsDefault = true, MinWidth = 100 };
        ok.Click += async (_, _) =>
        {
            var name = nameBox.Text?.Trim() ?? "";
            if (name.Length == 0)
            {
                var warn = new MessageDialog(Loc.T("new_profile.title"), Loc.T("new_profile.need_name"), confirm: false, kind: "warn");
                await warn.ShowDialog<bool>(this);
                return;
            }

            ProfileName = name;
            StartingPoint = copy.IsChecked == true ? ProfileTemplate.CopyOf
                : starter.IsChecked == true ? ProfileTemplate.Starter
                : ProfileTemplate.Blank;
            Close(true);
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        root.Children.Add(buttons);
        Content = root;
        Opened += (_, _) => nameBox.Focus();
    }

    private static RadioButton Option(string title, string hint, ProfileTemplate template, bool isChecked = false)
    {
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.SemiBold });
        text.Children.Add(new TextBlock
        {
            Text = hint,
            FontSize = 12,
            Opacity = 0.75,
            TextWrapping = TextWrapping.Wrap,
        });
        return new RadioButton
        {
            GroupName = "template",
            IsChecked = isChecked,
            Tag = template,
            Content = text,
            Margin = new Thickness(0, 0, 0, 6),
        };
    }
}
