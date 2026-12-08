using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using HiveShock.Live;
using HiveShock.Localization;

namespace HiveShock.Avalonia.Views.Dialogs;

/// <summary>Crear o editar una recompensa de puntos de HiveShock en el canal de Twitch.</summary>
public sealed class TwitchRewardDialog : Window
{
    public TwitchRewardSpec? Result { get; private set; }

    public TwitchRewardDialog(TwitchRewardSpec? existing = null)
    {
        Title = existing == null ? Loc.T("reward_dialog.new_title") : Loc.T("reward_dialog.edit_title");
        Width = 460;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        CanResize = false;
        ShowInTaskbar = false;

        var title = Field(existing?.Title ?? "", Loc.T("reward_dialog.name_placeholder"));
        title.MaxLength = TwitchRewardSpec.MaxTitleLength;
        var cost = Field(existing?.Cost.ToString() ?? "500", Loc.T("reward_dialog.points"));
        var prompt = Field(existing?.Prompt ?? "", Loc.T("reward_dialog.prompt_placeholder"));
        prompt.MaxLength = TwitchRewardSpec.MaxPromptLength;
        var cooldown = Field(Zero(existing?.GlobalCooldownSeconds), "0");
        var perStream = Field(Zero(existing?.MaxPerStream), "0");
        var perUser = Field(Zero(existing?.MaxPerUserPerStream), "0");

        var root = new StackPanel { Margin = new Thickness(22) };
        root.Children.Add(new TextBlock
        {
            Text = existing == null ? Loc.T("reward_dialog.create_heading") : Loc.T("reward_dialog.edit_heading"),
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 0, 0, 6),
        });
        root.Children.Add(Hint(
            Loc.T("reward_dialog.refund_hint")));

        root.Children.Add(Label(Loc.T("common.nombre")));
        root.Children.Add(title);
        root.Children.Add(Label(Loc.T("reward_dialog.cost")));
        root.Children.Add(cost);
        root.Children.Add(Label(Loc.T("reward_dialog.description")));
        root.Children.Add(prompt);

        var limits = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,*,12,*") };
        limits.Children.Add(Column(0, Loc.T("reward_dialog.cooldown"), cooldown));
        limits.Children.Add(Column(2, Loc.T("reward_dialog.per_stream"), perStream));
        limits.Children.Add(Column(4, Loc.T("reward_dialog.per_user"), perUser));
        root.Children.Add(limits);
        root.Children.Add(Hint(Loc.T("reward_dialog.zero_hint")));

        var cancel = new Button { Content = Loc.T("common.cancel"), Classes = { "secondary" }, IsCancel = true };
        cancel.Click += (_, _) => Close(false);
        var ok = new Button
        {
            Content = existing == null ? Loc.T("reward_dialog.create") : Loc.T("reward_dialog.save"),
            Classes = { "primary" },
            IsDefault = true,
            MinWidth = 120,
        };
        ok.Click += async (_, _) =>
        {
            if (!Number(cost, out var c) || !Number(cooldown, out var cd) || !Number(perStream, out var ps) ||
                !Number(perUser, out var pu))
            {
                await Warn(Loc.T("reward_dialog.bad_numbers"));
                return;
            }

            var spec = new TwitchRewardSpec(title.Text?.Trim() ?? "", c, prompt.Text?.Trim() ?? "", cd, ps, pu);
            if (spec.Validate() is { } problem)
            {
                await Warn(problem);
                return;
            }

            Result = spec;
            Close(true);
        };

        var buttons = new StackPanel
        {
            Classes = { "bar" },
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 12, 0, 0),
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        root.Children.Add(buttons);
        Content = root;
        Opened += (_, _) => title.Focus();
    }

    private async Task Warn(string message) =>
        await new MessageDialog(Loc.T("reward_dialog.warn_title"), message, confirm: false, kind: "warn").ShowDialog<bool>(this);

    private static string Zero(int? value) => (value ?? 0).ToString();

    private static bool Number(TextBox box, out int value)
    {
        var text = box.Text?.Trim() ?? "";
        if (text.Length == 0)
        {
            value = 0;
            return true;
        }

        return int.TryParse(text, out value);
    }

    private static StackPanel Column(int column, string label, TextBox box)
    {
        var panel = new StackPanel();
        Grid.SetColumn(panel, column);
        panel.Children.Add(Label(label));
        panel.Children.Add(box);
        return panel;
    }

    private static TextBlock Hint(string text) =>
        new()
        {
            Text = text,
            FontSize = 12,
            Opacity = 0.75,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 14),
        };

    private static TextBlock Label(string text) =>
        new()
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 0, 0, 4),
        };

    private static TextBox Field(string text, string placeholder) =>
        new()
        {
            Text = text,
            PlaceholderText = placeholder,
            Margin = new Thickness(0, 0, 0, 12),
        };
}
