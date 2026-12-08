using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using HiveShock.Avalonia.Services;
using HiveShock.Avalonia.Themes;
using HiveShock.Overlays;
using HiveShock.Localization;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>
/// Alertas de Twitch en pantalla (bits y canjes de puntos del canal), una detrás de otra. Mismas entradas, salidas y
/// confeti que <see cref="AlertView"/>; los bits toman el color de su gema. Lo usan la ventana y la vista previa.
/// </summary>
public sealed class TwitchAlertView : Grid
{
    public static readonly StyledProperty<TwitchAlertLook?> LookProperty =
        AvaloniaProperty.Register<TwitchAlertView, TwitchAlertLook?>(nameof(Look));

    public static readonly StyledProperty<TwitchAlertRequest?> AlertProperty =
        AvaloniaProperty.Register<TwitchAlertView, TwitchAlertRequest?>(nameof(Alert));

    public TwitchAlertLook? Look
    {
        get => GetValue(LookProperty);
        set => SetValue(LookProperty, value);
    }

    public TwitchAlertRequest? Alert
    {
        get => GetValue(AlertProperty);
        set => SetValue(AlertProperty, value);
    }

    private const int MaxQueue = 20;

    private readonly Panel _stage = new();
    private readonly Canvas _effects = OverlayKit.EffectsLayer();
    private readonly Queue<TwitchAlertRequest> _queue = new();
    private CancellationTokenSource _life = new();
    private bool _showing;

    public TwitchAlertView()
    {
        ClipToBounds = false;
        Children.Add(_stage);
        Children.Add(_effects);
        DetachedFromVisualTree += (_, _) =>
        {
            _life.Cancel();
            _life.Dispose();
            _life = new CancellationTokenSource();
            _queue.Clear();
            _stage.Children.Clear();
            _effects.Children.Clear();
            _showing = false;
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AlertProperty && change.NewValue is TwitchAlertRequest request)
        {
            Push(request);
        }
    }

    /// <summary>Encola una alerta (si el diseño la acepta) y la enseña cuando acabe la anterior.</summary>
    public void Push(TwitchAlertRequest request)
    {
        if (Look is not { } look || !look.Design.Normalized().Accepts(request.Kind, request.Amount))
        {
            return;
        }

        _queue.Enqueue(request);
        while (_queue.Count > MaxQueue)
        {
            _queue.Dequeue();
        }

        if (!_showing)
        {
            _ = ShowNextAsync();
        }
    }

    private async Task ShowNextAsync()
    {
        while (_queue.Count > 0 && Look is { } look && VisualRoot != null)
        {
            _showing = true;
            var request = _queue.Dequeue();
            var d = look.Design.Normalized();
            var u = Math.Clamp(look.Scale, 0.5, 3.0) / 1.5;
            var accent = OverlayLook.Parse(d.AccentFor(request.Kind, request.Amount), ThemeManager.OverlayAccent(ThemeManager.Current));
            var big = d.IsBig(request.Kind, request.Amount);
            var token = _life.Token;
            _stage.Opacity = d.Opacity;

            var card = Build(request, d, look.Look, accent, big, u, token);
            card.VerticalAlignment = d.Position switch
            {
                AlertDesign.PositionCenter => VerticalAlignment.Center,
                AlertDesign.PositionBottom => VerticalAlignment.Bottom,
                _ => VerticalAlignment.Top,
            };
            card.Margin = new Thickness(24 * u);
            _stage.Children.Add(card);

            await OverlayKit.RunAsync(AlertView.Entrance(d.Enter, u), card, token);
            if (token.IsCancellationRequested)
            {
                break;
            }

            if (big && card.TranslatePoint(new Point(card.Bounds.Width / 2, card.Bounds.Height / 2), _effects) is { } origin)
            {
                OverlayKit.Confetti(_effects, origin, accent, u, token);
            }

            try
            {
                await Task.Delay(d.Duration(big) - TimeSpan.FromMilliseconds(1050), token);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await OverlayKit.RunAsync(new Animation
            {
                Duration = TimeSpan.FromMilliseconds(450),
                Easing = new CubicEaseIn(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 1d), new Setter(ScaleTransform.ScaleXProperty, 1d), new Setter(ScaleTransform.ScaleYProperty, 1d) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 0d), new Setter(ScaleTransform.ScaleXProperty, 0.9), new Setter(ScaleTransform.ScaleYProperty, 0.9) } },
                },
            }, card, token);
            _stage.Children.Remove(card);
        }

        _showing = false;
    }

    private static Border Build(
        TwitchAlertRequest a, TwitchAlertDesign d, UiPreferences look, Color accent, bool big, double u, CancellationToken token)
    {
        var minimal = d.Style == AlertDesign.StyleMinimal;
        var card = d.Style == AlertDesign.StyleCard;
        var redeem = a.Kind == TwitchOverlayKinds.Redeem;
        var across = card ? HorizontalAlignment.Center : HorizontalAlignment.Left;

        var who = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(a.User) ? Loc.T("sample.someone") : a.User,
            FontSize = (minimal ? 22 : 30) * u,
            FontWeight = FontWeight.Black,
            Foreground = new SolidColorBrush(accent),
            HorizontalAlignment = across,
            VerticalAlignment = VerticalAlignment.Center,
            Effect = new DropShadowEffect { OffsetY = 2, BlurRadius = 8, Opacity = 0.5, Color = Colors.Black },
        };
        var what = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8 * u,
            HorizontalAlignment = across,
            VerticalAlignment = VerticalAlignment.Center,
        };
        what.Children.Add(new TextBlock
        {
            Text = d.Line(a.Kind, a.Amount, a.Title),
            FontSize = (minimal ? 22 : 24) * u,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(OverlayLook.GiftText(look)),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 520 * u,
        });
        if (redeem && d.ShowCost && a.Amount > 0 && !d.CostInText)
        {
            what.Children.Add(CostPill(a.Amount, accent, minimal, u, token));
        }

        var text = new StackPanel
        {
            Orientation = minimal ? Orientation.Horizontal : Orientation.Vertical,
            Spacing = minimal ? 8 * u : 2 * u,
            VerticalAlignment = VerticalAlignment.Center,
        };
        text.Children.Add(who);
        text.Children.Add(what);

        // Lo que lanza en el juego según las reglas de Twitch («Curar»).
        var effect = d.EffectLine(a.Effect);
        if (effect.Length > 0)
        {
            var fx = EffectPill(effect, accent, minimal, u, token);
            fx.HorizontalAlignment = across;
            if (minimal)
            {
                what.Children.Add(fx);
            }
            else
            {
                fx.Margin = new Thickness(0, 6 * u, 0, 0);
                text.Children.Add(fx);
            }
        }

        var message = redeem ? a.Message.Trim() : TwitchAlertDesign.CleanMessage(a.Message);
        if (d.ShowMessage && !minimal && message.Length > 0)
        {
            text.Children.Add(new TextBlock
            {
                Text = "“" + message + "”",
                FontSize = 19 * u,
                FontStyle = FontStyle.Italic,
                FontWeight = FontWeight.SemiBold,
                Foreground = new SolidColorBrush(OverlayLook.GiftText(look), 0.9),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 560 * u,
                Margin = new Thickness(0, 4 * u, 0, 0),
                HorizontalAlignment = across,
                TextAlignment = card ? TextAlignment.Center : TextAlignment.Left,
            });
        }

        var layout = new StackPanel
        {
            Orientation = card ? Orientation.Vertical : Orientation.Horizontal,
            Spacing = (minimal ? 10 : 16) * u,
        };
        if (!minimal)
        {
            layout.Children.Add(Picture(redeem, d.IconSize * u, accent, token));
        }

        layout.Children.Add(text);

        var opacity = d.ResolveBackground(OverlayLook.BackgroundOpacity(look));
        return new Border
        {
            Child = layout,
            HorizontalAlignment = HorizontalAlignment.Center,
            Padding = minimal ? new Thickness(24 * u, 8 * u)
                : card ? new Thickness(30 * u, 18 * u)
                : new Thickness(16 * u, 14 * u, 28 * u, 14 * u),
            CornerRadius = new CornerRadius(minimal ? 999 : 18 * u),
            Background = OverlayKit.CardBrush(OverlayLook.Card(look), opacity),
            BorderBrush = new SolidColorBrush(accent),
            BorderThickness = new Thickness(big ? 3 : 2),
            BoxShadow = new BoxShadows(
                new BoxShadow { OffsetY = 10 * u, Blur = 34 * u, Color = Color.FromArgb(115, 0, 0, 0) },
                [new BoxShadow { Blur = 28 * u, Color = OverlayKit.WithAlpha(accent, 0.5) }]),
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = OverlayKit.AnimatableTransform(),
            Opacity = 0,
        };
    }

    /// <summary>Píldora con el coste del canje (icono de puntos y número), que entra con un rebote.</summary>
    /// <summary>Píldora con el efecto que lanza (rayo + nombre), del color de la alerta.</summary>
    private static Border EffectPill(string text, Color accent, bool minimal, double u, CancellationToken token)
    {
        var size = (minimal ? 16 : 17) * u;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 * u };
        row.Children.Add(new global::Avalonia.Controls.Shapes.Path
        {
            Data = OverlayKit.Bolt, Fill = Brushes.White, Stretch = Stretch.Uniform, Width = size, Height = size,
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = FontWeight.ExtraBold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 520 * u,
        });
        var pill = new Border
        {
            Background = new SolidColorBrush(accent),
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(8 * u, 3 * u, 12 * u, 3 * u),
            VerticalAlignment = VerticalAlignment.Center,
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = OverlayKit.AnimatableTransform(),
            BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 2 * u, Blur = 10 * u, Color = Color.FromArgb(90, 0, 0, 0) }),
            Child = row,
        };
        var pop = OverlayKit.Scale(TimeSpan.FromMilliseconds(500), 1, new BackEaseOut(), (0, 0.01), (1, 1));
        pop.Delay = TimeSpan.FromMilliseconds(450);
        pop.FillMode = FillMode.Both;
        _ = OverlayKit.RunAsync(pop, pill, token);
        return pill;
    }

    private static Border CostPill(int cost, Color accent, bool minimal, double u, CancellationToken token)
    {
        var size = (minimal ? 20 : 22) * u;
        var ink = new SolidColorBrush(Color.Parse("#111111"));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 * u };
        row.Children.Add(new global::Avalonia.Controls.Shapes.Path
        {
            Data = OverlayKit.Points, Fill = ink, Stretch = Stretch.Uniform, Width = size * 0.85, Height = size * 0.85,
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(new TextBlock
        {
            Text = cost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture),
            FontSize = size,
            FontWeight = FontWeight.Black,
            Foreground = ink,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var pill = new Border
        {
            Background = new SolidColorBrush(accent),
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(10 * u, 0),
            VerticalAlignment = VerticalAlignment.Center,
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = OverlayKit.AnimatableTransform(),
            Child = row,
        };
        var pop = OverlayKit.Scale(TimeSpan.FromMilliseconds(500), 1, new BackEaseOut(), (0, 0.01), (1, 1));
        pop.Delay = TimeSpan.FromMilliseconds(350);
        pop.FillMode = FillMode.Both;
        _ = OverlayKit.RunAsync(pop, pill, token);
        return pill;
    }

    private static Control Picture(bool redeem, double size, Color accent, CancellationToken token)
    {
        var pic = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center };
        var halo = new Ellipse
        {
            Margin = new Thickness(-size * 0.18),
            Fill = OverlayKit.Halo(accent, 90),
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = OverlayKit.AnimatableTransform(),
        };
        OverlayKit.Loop(halo, AlertView.WithInfinite(
            OverlayKit.Scale(TimeSpan.FromSeconds(1.6), 1, new SineEaseInOut(), (0, 1), (0.5, 1.12), (1, 1))));
        pic.Children.Add(halo);

        var image = redeem ? OverlayKit.Icon(OverlayKit.Points, size * 0.8, accent) : OverlayKit.GemIcon(size * 0.8, accent);
        image.HorizontalAlignment = HorizontalAlignment.Center;
        image.VerticalAlignment = VerticalAlignment.Center;
        image.RenderTransformOrigin = RelativePoint.Center;
        image.RenderTransform = OverlayKit.AnimatableTransform();
        pic.Children.Add(image);

        _ = OverlayKit.RunAsync(new Animation
        {
            Duration = TimeSpan.FromMilliseconds(700),
            Delay = TimeSpan.FromMilliseconds(100),
            Easing = new BackEaseOut(),
            FillMode = FillMode.Both,
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(ScaleTransform.ScaleXProperty, 0d), new Setter(ScaleTransform.ScaleYProperty, 0d), new Setter(RotateTransform.AngleProperty, -25d) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1d), new Setter(ScaleTransform.ScaleYProperty, 1d), new Setter(RotateTransform.AngleProperty, 0d) } },
            },
        }, image, token);
        return pic;
    }
}
