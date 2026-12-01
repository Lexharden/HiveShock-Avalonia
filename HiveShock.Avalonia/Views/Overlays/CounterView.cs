using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using HiveShock.Avalonia.Services;
using HiveShock.Avalonia.Themes;
using HiveShock.Overlays;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>
/// Contador de vidas / muertes con icono, animación al cambiar, «+1 / −1» flotante y aviso de pocas vidas.
/// Lo usan la ventana para OBS y la vista previa; mismas reglas que la página web (<see cref="CounterDesign"/>).
/// </summary>
public sealed class CounterView : Grid
{
    public static readonly StyledProperty<CounterPreview?> PreviewProperty =
        AvaloniaProperty.Register<CounterView, CounterPreview?>(nameof(Preview));

    public CounterPreview? Preview
    {
        get => GetValue(PreviewProperty);
        set => SetValue(PreviewProperty, value);
    }

    private readonly Border _box = new();
    private readonly Canvas _effects = OverlayKit.EffectsLayer();
    private CancellationTokenSource _life = new();
    private CounterPreview? _state;
    private int? _shown;

    public CounterView()
    {
        Children.Add(_box);
        Children.Add(_effects);
        AttachedToVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged += OnThemeChanged;
            Render(animateChange: false);
        };
        DetachedFromVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            Cancel();
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PreviewProperty && change.NewValue is CounterPreview preview)
        {
            Apply(preview);
        }
    }

    /// <summary>Dibuja el estado; si solo cambió el número, lo anima.</summary>
    public void Apply(CounterPreview state)
    {
        _state = state;
        Render(animateChange: true);
    }

    private void OnThemeChanged(AppTheme _) => Render(animateChange: false);

    private void Cancel()
    {
        _life.Cancel();
        _life.Dispose();
        _life = new CancellationTokenSource();
    }

    private void Render(bool animateChange)
    {
        if (_state is not { } st)
        {
            return;
        }

        Cancel();
        _effects.Children.Clear();
        var d = st.Design.Normalized();
        var look = st.Look;
        var u = Math.Clamp(st.Scale, 0.5, 3.0) / 1.5;
        var accent = OverlayLook.Parse(d.AccentColor, ThemeManager.OverlayAccent(ThemeManager.Current));
        var warn = d.IsWarning(st.Value);
        var numberColor = warn ? OverlayKit.Danger : OverlayLook.Number(look);
        var boxed = look.OverlayShowBackground && d.Style != CounterDesign.StyleMinimal;
        var opacity = OverlayLook.BackgroundOpacity(look, d.BackgroundOpacity);
        var badge = d.Style == CounterDesign.StyleBadge;
        Opacity = d.Opacity;
        var numberSize = OverlayLook.NumberSize(look) * u * (badge ? 0.6 : 1);
        var iconSize = OverlayLook.NumberSize(look) * u * (badge ? 0.5 : 0.62);
        var align = OverlayLook.AlignCenter(look) ? HorizontalAlignment.Center : HorizontalAlignment.Left;

        _box.Margin = new Thickness(8 * u);
        _box.HorizontalAlignment = align;
        _box.VerticalAlignment = VerticalAlignment.Top;
        _box.CornerRadius = new CornerRadius(badge ? 999 : 18 * u);
        _box.Padding = !boxed ? new Thickness(6 * u)
            : badge ? new Thickness(14 * u, 8 * u, 22 * u, 8 * u)
            : new Thickness(26 * u, 14 * u);
        _box.Background = boxed ? OverlayKit.CardBrush(OverlayLook.Card(look), opacity, 0.08) : Brushes.Transparent;
        _box.BorderThickness = new Thickness(boxed ? 1 : 0);
        _box.BorderBrush = boxed
            ? new SolidColorBrush(warn ? OverlayKit.Danger : OverlayLook.Border(look), warn ? 0.8 : opacity)
            : Brushes.Transparent;
        _box.BoxShadow = !boxed ? default
            : warn ? OverlayKit.Glow(OverlayKit.Danger, u, 115)
            : OverlayKit.Shadow(u);

        // Número (con su capa para el número viejo al rodar y el «+1» flotante).
        var digitsBrush = new SolidColorBrush(numberColor);
        var digits = Digits(st.Value.ToString(), numberSize, digitsBrush, d.Style == CounterDesign.StyleMinimal);
        // Los dígitos van recortados (al rodar, el número viejo sale por arriba como un cuentakilómetros);
        // el «+1 / −1» va fuera del recorte para poder flotar por encima.
        var number = new Grid { ClipToBounds = d.ChangeAnimation == CounterDesign.ChangeRoll };
        number.Children.Add(digits);
        var numberHost = new Grid { ClipToBounds = false };
        numberHost.Children.Add(number);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 * u, HorizontalAlignment = align };
        var iconName = d.ResolveIcon(st.Lives);
        Control? icon = null;
        if (OverlayKit.IconGeometry(iconName) is { } geometry)
        {
            icon = OverlayKit.Icon(geometry, iconSize, warn ? OverlayKit.Danger : accent);
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.RenderTransformOrigin = RelativePoint.Center;
            icon.RenderTransform = OverlayKit.AnimatableTransform();
            row.Children.Add(icon);
        }

        row.Children.Add(numberHost);

        TextBlock? title = null;
        if (d.TitlePosition != CounterDesign.TitleHidden)
        {
            title = new TextBlock
            {
                Text = st.Title.ToUpperInvariant(),
                FontSize = OverlayLook.TitleSize(look) * u * (badge ? 0.9 : 1),
                FontWeight = FontWeight.ExtraBold,
                LetterSpacing = 1.4 * u,
                Foreground = new SolidColorBrush(OverlayLook.Title(look)),
                HorizontalAlignment = align,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        var content = new StackPanel
        {
            Orientation = badge ? Orientation.Horizontal : Orientation.Vertical,
            Spacing = (badge ? 10 : 4) * u,
            HorizontalAlignment = align,
        };
        if (badge)
        {
            content.Children.Add(row);
            if (title != null)
            {
                content.Children.Add(title);
            }
        }
        else
        {
            if (title != null && d.TitlePosition == CounterDesign.TitleTop)
            {
                content.Children.Add(title);
            }

            content.Children.Add(row);
            if (title != null && d.TitlePosition == CounterDesign.TitleBottom)
            {
                content.Children.Add(title);
            }
        }

        _box.Child = content;
        var token = _life.Token;

        if (warn && icon != null)
        {
            OverlayKit.Loop(icon, OverlayKit.Heartbeat());
        }

        if (animateChange && _shown is { } previous && previous != st.Value)
        {
            var delta = st.Value - previous;
            AnimateChange(d, digits, number, previous, numberSize, digitsBrush, token);
            if (d.FlashOnChange && !warn)
            {
                Flash(digitsBrush, delta < 0 ? OverlayKit.Danger : OverlayKit.Success, numberColor, token);
            }

            if (d.ShowDelta)
            {
                FloatDelta(numberHost, delta, numberSize, token);
            }
        }

        _shown = st.Value;
    }

    private static TextBlock Digits(string text, double size, IBrush brush, bool strong) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = FontWeight.Black,
        Foreground = brush,
        LineHeight = size,
        VerticalAlignment = VerticalAlignment.Center,
        RenderTransformOrigin = RelativePoint.Center,
        RenderTransform = OverlayKit.AnimatableTransform(),
        Effect = new DropShadowEffect
        {
            OffsetY = 3,
            BlurRadius = strong ? 4 : 12,
            Opacity = strong ? 1 : 0.5,
            Color = Colors.Black,
        },
    };

    private static void AnimateChange(CounterDesign d, TextBlock digits, Grid number, int previous, double size, IBrush brush, CancellationToken token)
    {
        switch (d.ChangeAnimation)
        {
            case CounterDesign.ChangePop:
                _ = OverlayKit.RunAsync(OverlayKit.Pop(), digits, token);
                break;
            case CounterDesign.ChangeBounce:
                _ = OverlayKit.RunAsync(OverlayKit.Move(TimeSpan.FromMilliseconds(700), new LinearEasing(), FillMode.None,
                    (0, -size * 0.3, 1), (0.45, size * 0.08, 1), (0.7, -size * 0.04, 1), (1, 0, 1)), digits, token);
                break;
            case CounterDesign.ChangeRoll:
                var old = Digits(previous.ToString(), size, brush, false);
                old.HorizontalAlignment = HorizontalAlignment.Left;
                number.Children.Add(old);
                _ = OverlayKit.RunAsync(OverlayKit.Move(TimeSpan.FromMilliseconds(450), new CubicEaseOut(), FillMode.Both,
                    (0, size * 0.7, 0), (1, 0, 1)), digits, token);
                _ = RollOut(old, number, size, token);
                break;
        }
    }

    private static async Task RollOut(TextBlock old, Grid number, double size, CancellationToken token)
    {
        await OverlayKit.RunAsync(OverlayKit.Move(TimeSpan.FromMilliseconds(450), new CubicEaseIn(), FillMode.Forward,
            (0, 0, 1), (1, -size * 0.7, 0)), old, token);
        number.Children.Remove(old);
    }

    private static void Flash(SolidColorBrush brush, Color flash, Color normal, CancellationToken token)
    {
        var anim = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(1100),
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(SolidColorBrush.ColorProperty, flash) } },
                new KeyFrame { Cue = new Cue(0.4), Setters = { new Setter(SolidColorBrush.ColorProperty, flash) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(SolidColorBrush.ColorProperty, normal) } },
            },
        };
        _ = OverlayKit.RunAsync(anim, brush, token);
    }

    private static void FloatDelta(Grid number, int delta, double size, CancellationToken token)
    {
        var label = new TextBlock
        {
            Text = (delta > 0 ? "+" : "−") + Math.Abs(delta),
            FontSize = size * 0.38,
            FontWeight = FontWeight.Black,
            Foreground = new SolidColorBrush(delta < 0 ? OverlayKit.Danger : OverlayKit.Success),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 0, -size * 0.38 * 1.2, 0),
            RenderTransform = new TranslateTransform(),
            IsHitTestVisible = false,
        };
        number.Children.Add(label);
        _ = RemoveAfter(label, number, size, token);
    }

    private static async Task RemoveAfter(TextBlock label, Grid number, double size, CancellationToken token)
    {
        await OverlayKit.RunAsync(OverlayKit.Move(TimeSpan.FromMilliseconds(1300), new CubicEaseOut(), FillMode.Forward,
            (0, 0, 1), (1, -size * 0.45, 0)), label, token);
        number.Children.Remove(label);
    }
}
