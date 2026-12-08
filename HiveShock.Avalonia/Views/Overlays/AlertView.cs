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
/// Alertas en pantalla (regalos y seguidores), una detrás de otra. Ocupa un área fija y coloca cada alerta arriba,
/// al centro o abajo según el diseño. Lo usan la ventana para OBS y la vista previa (<see cref="AlertDesign"/>).
/// </summary>
public sealed class AlertView : Grid
{
    public static readonly StyledProperty<AlertLook?> LookProperty =
        AvaloniaProperty.Register<AlertView, AlertLook?>(nameof(Look));

    public static readonly StyledProperty<AlertRequest?> AlertProperty =
        AvaloniaProperty.Register<AlertView, AlertRequest?>(nameof(Alert));

    public AlertLook? Look
    {
        get => GetValue(LookProperty);
        set => SetValue(LookProperty, value);
    }

    public AlertRequest? Alert
    {
        get => GetValue(AlertProperty);
        set => SetValue(AlertProperty, value);
    }

    private const int MaxQueue = 20;

    private readonly Panel _stage = new();
    private readonly Canvas _effects = OverlayKit.EffectsLayer();
    private readonly Queue<AlertRequest> _queue = new();
    private CancellationTokenSource _life = new();
    private bool _showing;

    public AlertView()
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
        if (change.Property == AlertProperty && change.NewValue is AlertRequest request)
        {
            Push(request);
        }
    }

    /// <summary>Encola una alerta (si el diseño la acepta) y la enseña cuando acabe la anterior.</summary>
    public void Push(AlertRequest request)
    {
        if (Look is not { } look || !look.Design.Normalized().Accepts(request.Kind, request.Diamonds, request.Count))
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
            var accent = OverlayLook.Parse(d.AccentColor, ThemeManager.OverlayAccent(ThemeManager.Current));
            var big = d.IsBig(request.Kind, request.Diamonds, request.Count);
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

            await OverlayKit.RunAsync(Entrance(d.Enter, u), card, token);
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

    internal static Animation Entrance(string enter, double u)
    {
        var from = new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0d) } };
        var to = new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 1d) } };
        Easing easing = new BackEaseOut();
        switch (enter)
        {
            case AlertDesign.EnterPop:
                from.Setters.Add(new Setter(ScaleTransform.ScaleXProperty, 0.3));
                from.Setters.Add(new Setter(ScaleTransform.ScaleYProperty, 0.3));
                to.Setters.Add(new Setter(ScaleTransform.ScaleXProperty, 1d));
                to.Setters.Add(new Setter(ScaleTransform.ScaleYProperty, 1d));
                easing = new ElasticEaseOut();
                break;
            case AlertDesign.EnterSlide:
                from.Setters.Add(new Setter(TranslateTransform.XProperty, -120 * u));
                to.Setters.Add(new Setter(TranslateTransform.XProperty, 0d));
                break;
            case AlertDesign.EnterFade:
                easing = new CubicEaseOut();
                break;
            default:
                from.Setters.Add(new Setter(TranslateTransform.YProperty, -60 * u));
                from.Setters.Add(new Setter(ScaleTransform.ScaleXProperty, 0.9));
                from.Setters.Add(new Setter(ScaleTransform.ScaleYProperty, 0.9));
                to.Setters.Add(new Setter(TranslateTransform.YProperty, 0d));
                to.Setters.Add(new Setter(ScaleTransform.ScaleXProperty, 1d));
                to.Setters.Add(new Setter(ScaleTransform.ScaleYProperty, 1d));
                break;
        }

        return new Animation
        {
            Duration = TimeSpan.FromMilliseconds(enter == AlertDesign.EnterPop ? 900 : 600),
            Easing = easing,
            FillMode = FillMode.Both,
            Children = { from, to },
        };
    }

    private static Border Build(AlertRequest a, AlertDesign d, UiPreferences look, Color accent, bool big, double u, CancellationToken token)
    {
        var minimal = d.Style == AlertDesign.StyleMinimal;
        var card = d.Style == AlertDesign.StyleCard;

        var who = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(a.User) ? Loc.T("sample.someone") : a.User,
            FontSize = (minimal ? 22 : 30) * u,
            FontWeight = FontWeight.Black,
            Foreground = new SolidColorBrush(accent),
            HorizontalAlignment = card ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Effect = new DropShadowEffect { OffsetY = 2, BlurRadius = 8, Opacity = 0.5, Color = Colors.Black },
        };
        var what = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8 * u,
            HorizontalAlignment = card ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        what.Children.Add(new TextBlock
        {
            Text = d.Line(a.Kind, a.Title, a.Count),
            FontSize = (minimal ? 22 : 24) * u,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(OverlayLook.GiftText(look)),
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (a.Kind != "follow" && a.Count > 1 && !d.CountInText)
        {
            var badge = new Border
            {
                Background = new SolidColorBrush(accent),
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(10 * u, 0),
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = OverlayKit.AnimatableTransform(),
                Child = new TextBlock
                {
                    Text = "×" + a.Count,
                    FontSize = (minimal ? 20 : 22) * u,
                    FontWeight = FontWeight.Black,
                    Foreground = new SolidColorBrush(Color.Parse("#111111")),
                },
            };
            what.Children.Add(badge);
            var pop = OverlayKit.Scale(TimeSpan.FromMilliseconds(500), 1, new BackEaseOut(), (0, 0.01), (1, 1));
            pop.Delay = TimeSpan.FromMilliseconds(350);
            pop.FillMode = FillMode.Both;
            _ = OverlayKit.RunAsync(pop, badge, token);
        }

        var text = new StackPanel
        {
            Orientation = minimal ? Orientation.Horizontal : Orientation.Vertical,
            Spacing = minimal ? 8 * u : 2 * u,
            VerticalAlignment = VerticalAlignment.Center,
        };
        text.Children.Add(who);
        text.Children.Add(what);

        var layout = new StackPanel
        {
            Orientation = card ? Orientation.Vertical : Orientation.Horizontal,
            Spacing = (minimal ? 10 : 16) * u,
        };
        if (!minimal)
        {
            layout.Children.Add(Picture(a, d, accent, u, token));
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

    private static Control Picture(AlertRequest a, AlertDesign d, Color accent, double u, CancellationToken token)
    {
        var size = d.ImageSize * u;
        var pic = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center };
        var halo = new Ellipse
        {
            Margin = new Thickness(-size * 0.18),
            Fill = OverlayKit.Halo(accent, 90),
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = OverlayKit.AnimatableTransform(),
        };
        OverlayKit.Loop(halo, WithInfinite(OverlayKit.Scale(TimeSpan.FromSeconds(1.6), 1, new SineEaseInOut(), (0, 1), (0.5, 1.12), (1, 1))));
        pic.Children.Add(halo);

        Control image = GiftImageLoader.Load(a.ImagePath) is { } bitmap
            ? new Image { Source = bitmap, Stretch = Stretch.Uniform }
            : OverlayKit.Icon(a.Kind == "follow" ? OverlayKit.Heart : OverlayKit.GiftBox, size * 0.8, accent);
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

    internal static Animation WithInfinite(Animation animation)
    {
        animation.IterationCount = IterationCount.Infinite;
        return animation;
    }
}
