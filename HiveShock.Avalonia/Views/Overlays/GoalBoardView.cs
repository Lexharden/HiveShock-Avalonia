using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using HiveShock.Avalonia.Services;
using HiveShock.Avalonia.Themes;
using HiveShock.Live;
using HiveShock.Overlays;
using HiveShock.Localization;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>
/// Panel de metas: tarjetas, barras o anillos que se llenan animados, se turnan si no caben y celebran al completarse.
/// Lo usan la ventana para OBS y la vista previa; mismas reglas que la web (<see cref="GoalDesign"/>).
/// </summary>
public sealed class GoalBoardView : Grid
{
    public static readonly StyledProperty<GoalPreview?> PreviewProperty =
        AvaloniaProperty.Register<GoalBoardView, GoalPreview?>(nameof(Preview));

    public GoalPreview? Preview
    {
        get => GetValue(PreviewProperty);
        set => SetValue(PreviewProperty, value);
    }

    private readonly Border _box = new();
    private readonly StackPanel _stack = new();
    private readonly UniformGrid _grid = new();
    private readonly Canvas _effects = OverlayKit.EffectsLayer();
    private readonly DispatcherTimer _rotate = new();
    private readonly Dictionary<string, GoalSnapshot> _previous = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _fractions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Border> _cards = new(StringComparer.Ordinal);
    private CancellationTokenSource _life = new();
    private GoalPreview? _state;
    private IReadOnlyList<GoalSnapshot> _items = [];
    private int _page;
    private bool _busy;
    private int _generation;

    public GoalBoardView()
    {
        _box.Child = _stack;
        _stack.Children.Add(_grid);
        Children.Add(_box);
        Children.Add(_effects);
        _rotate.Tick += async (_, _) =>
        {
            _rotate.Stop();
            await FlipAsync(_page + 1);
        };
        AttachedToVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged += OnThemeChanged;
            Draw(animateIn: false);
            Schedule();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            _rotate.Stop();
            Cancel();
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PreviewProperty && change.NewValue is GoalPreview preview)
        {
            Apply(preview);
        }
    }

    /// <summary>Nuevas metas o nuevo diseño: redibuja sin perder la página y celebra las que se acaban de completar.</summary>
    public async void Apply(GoalPreview state)
    {
        var designChanged = _state == null || _state.Design != state.Design;
        _state = state;
        var d = state.Design.Normalized();
        _items = d.Visible(state.Goals);
        _generation++;
        _busy = false;
        if (designChanged)
        {
            _page = 0;
        }

        var completed = new List<int>();
        for (var i = 0; i < _items.Count; i++)
        {
            var goal = _items[i];
            if (_previous.TryGetValue(goal.Id, out var before) && GoalDesign.JustCompleted(before, goal))
            {
                completed.Add(i);
            }

            _previous[goal.Id] = goal;
        }

        Draw(animateIn: false);
        Schedule();
        if (completed.Count == 0 || d.Celebrate == GoalDesign.CelebrateNone || VisualRoot == null)
        {
            return;
        }

        var first = completed[0];
        var onPage = !d.Rotates(_items.Count) || first / d.MaxVisible == _page;
        if (!onPage)
        {
            await FlipAsync(first / d.MaxVisible);
        }

        // Después de colocar las tarjetas: el confeti sale del centro de la meta.
        var ids = completed.Select(i => _items[i].Id).ToList();
        Dispatcher.UIThread.Post(() => ids.ForEach(id => Celebrate(id, d)), DispatcherPriority.Background);
    }

    private void OnThemeChanged(AppTheme _) => Draw(animateIn: false);

    private void Cancel()
    {
        _life.Cancel();
        _life.Dispose();
        _life = new CancellationTokenSource();
    }

    private double Unit => Math.Clamp(_state?.Scale ?? 1.5, 0.5, 3.0) / 1.5;

    private Color Accent => OverlayLook.Parse(_state?.Design.AccentColor, ThemeManager.OverlayAccent(ThemeManager.Current));

    private void Schedule()
    {
        _rotate.Stop();
        if (_state is not { } st || VisualRoot == null)
        {
            return;
        }

        var d = st.Design.Normalized();
        if (!d.Rotates(_items.Count))
        {
            return;
        }

        _rotate.Interval = TimeSpan.FromSeconds(d.RotateSeconds);
        _rotate.Start();
    }

    private async Task FlipAsync(int page)
    {
        if (_state is not { } st || _busy)
        {
            return;
        }

        var d = st.Design.Normalized();
        var gen = _generation;
        _busy = true;
        if (d.Transition != GiftBoard.TransitionNone)
        {
            var duration = TimeSpan.FromMilliseconds(d.TransitionMs);
            var step = Step(d, _grid.Children.Count);
            var token = _life.Token;
            await Task.WhenAll(_grid.Children.OfType<Control>().Select((c, k) =>
                OverlayKit.RunAsync(OverlayKit.Transition(d.Transition, false, duration, step * k, Unit), c, token)));
        }

        if (gen != _generation)
        {
            return;
        }

        _page = page;
        _busy = false;
        Draw(animateIn: true);
        Schedule();
    }

    private static TimeSpan Step(GoalDesign d, int count) =>
        count > 1 ? TimeSpan.FromMilliseconds(Math.Min(90, d.TransitionMs * 0.6 / count)) : TimeSpan.Zero;

    private void Draw(bool animateIn)
    {
        if (_state is not { } st)
        {
            return;
        }

        Cancel();
        _cards.Clear();
        _effects.Children.Clear();
        var d = st.Design.Normalized();
        var look = st.Look;
        var u = Unit;
        var boxed = look.OverlayShowBackground;
        var opacity = OverlayLook.BackgroundOpacity(look, d.BackgroundOpacity);
        Opacity = d.Opacity;
        var align = OverlayLook.AlignCenter(look) ? HorizontalAlignment.Center : HorizontalAlignment.Left;

        _box.Margin = new Thickness(8 * u);
        _box.HorizontalAlignment = align;
        _box.VerticalAlignment = VerticalAlignment.Top;
        _box.Padding = new Thickness(boxed ? 14 * u : 4 * u);
        _box.CornerRadius = new CornerRadius(18 * u);
        _box.Background = boxed ? OverlayKit.CardBrush(OverlayLook.Card(look), opacity, 0.08) : Brushes.Transparent;
        _box.BorderThickness = new Thickness(boxed ? 1 : 0);
        _box.BorderBrush = boxed ? new SolidColorBrush(OverlayLook.Border(look), opacity) : Brushes.Transparent;
        _box.BoxShadow = boxed ? OverlayKit.Shadow(u) : default;

        _grid.Children.Clear();
        _stack.Children.Clear();
        if (_items.Count == 0)
        {
            _stack.Children.Add(new TextBlock
            {
                Text = Loc.T("goal_board.empty"),
                FontSize = OverlayLook.TitleSize(look) * u,
                Foreground = new SolidColorBrush(OverlayLook.Title(look)),
            });
            return;
        }

        _stack.Children.Add(_grid);
        var shown = d.Page(_items, _page);
        _grid.Columns = Math.Min(d.Columns, shown.Count);
        _grid.RowSpacing = 12 * u;
        _grid.ColumnSpacing = 12 * u;
        var duration = TimeSpan.FromMilliseconds(d.TransitionMs);
        var step = Step(d, shown.Count);
        var token = _life.Token;
        for (var k = 0; k < shown.Count; k++)
        {
            var card = BuildGoal(shown[k], d, look, u, token);
            _cards[shown[k].Id] = card;
            _grid.Children.Add(card);
            if (animateIn && d.Transition != GiftBoard.TransitionNone)
            {
                _ = OverlayKit.RunAsync(OverlayKit.Transition(d.Transition, true, duration, step * k, u), card, token);
            }
        }
    }

    private Border BuildGoal(GoalSnapshot goal, GoalDesign d, UiPreferences look, double u, CancellationToken token)
    {
        var accent = Accent;
        var fraction = GoalDesign.Fraction(goal);
        var before = _fractions.TryGetValue(goal.Id, out var f) ? f : fraction;
        _fractions[goal.Id] = fraction;
        var done = fraction >= 1;
        var fillColor = done ? OverlayKit.Success : accent;
        var center = OverlayLook.AlignCenter(look) && d.Style != GoalDesign.StyleBar;
        var align = center ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        var gifts = Gifts(goal);

        var label = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(goal.Label) ? Loc.T("goals.default_name") : goal.Label,
            FontSize = OverlayLook.TitleSize(look) * u,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(OverlayLook.Title(look)),
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = center ? TextAlignment.Center : TextAlignment.Left,
            HorizontalAlignment = align,
            MaxWidth = 300 * u,
        };

        var numbers = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 * u, HorizontalAlignment = align };
        var numberScale = d.Style switch { GoalDesign.StyleBar => 0.34, GoalDesign.StyleRing => 0.3, _ => 0.5 };
        TextBlock? count = null;
        if (d.ShowCount)
        {
            count = new TextBlock
            {
                Text = goal.ProgressText,
                FontSize = OverlayLook.NumberSize(look) * u * numberScale,
                FontWeight = FontWeight.Black,
                Foreground = new SolidColorBrush(OverlayLook.Number(look)),
                VerticalAlignment = VerticalAlignment.Bottom,
                RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = OverlayKit.AnimatableTransform(),
                Effect = new DropShadowEffect { OffsetY = 2, BlurRadius = 8, Opacity = 0.45, Color = Colors.Black },
            };
            numbers.Children.Add(count);
        }

        if (d.ShowPercent)
        {
            numbers.Children.Add(new TextBlock
            {
                Text = $"{Math.Round(fraction * 100)}%",
                FontSize = OverlayLook.TitleSize(look) * u * 1.05,
                FontWeight = FontWeight.ExtraBold,
                Foreground = new SolidColorBrush(accent),
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 3 * u),
            });
        }

        var body = new StackPanel { Spacing = 6 * u, HorizontalAlignment = align };
        switch (d.Style)
        {
            case GoalDesign.StyleRing:
                body.Children.Add(Ring(gifts, d, fraction, before, fillColor, accent, u, look, token));
                body.Children.Add(label);
                if (numbers.Children.Count > 0)
                {
                    body.Children.Add(numbers);
                }

                break;
            case GoalDesign.StyleBar:
                var row = new DockPanel { LastChildFill = true };
                if (d.ShowIcons && gifts.Count > 0)
                {
                    var icon = Icons(gifts.Take(1), 34 * u);
                    icon.Margin = new Thickness(0, 0, 12 * u, 0);
                    DockPanel.SetDock(icon, Dock.Left);
                    row.Children.Add(icon);
                }

                if (numbers.Children.Count > 0)
                {
                    numbers.Margin = new Thickness(12 * u, 0, 0, 0);
                    numbers.VerticalAlignment = VerticalAlignment.Center;
                    DockPanel.SetDock(numbers, Dock.Right);
                    row.Children.Add(numbers);
                }

                var mid = new StackPanel { Spacing = 6 * u, VerticalAlignment = VerticalAlignment.Center };
                mid.Children.Add(label);
                mid.Children.Add(Bar(d, fraction, before, fillColor, accent, 160 * u, u, token));
                row.Children.Add(mid);
                body.Children.Add(row);
                break;
            default:
                if (d.ShowIcons && gifts.Count > 0)
                {
                    var icons = Icons(gifts.Take(4), 40 * u);
                    icons.HorizontalAlignment = align;
                    body.Children.Add(icons);
                }

                body.Children.Add(label);
                if (numbers.Children.Count > 0)
                {
                    body.Children.Add(numbers);
                }

                body.Children.Add(Bar(d, fraction, before, fillColor, accent, 200 * u, u, token));
                break;
        }

        var card = new Border
        {
            Child = body,
            Tag = count,
            Padding = new Thickness(14 * u, 12 * u),
            CornerRadius = new CornerRadius(14 * u),
            BorderThickness = new Thickness(2),
            MinWidth = (d.Style == GoalDesign.StyleRing ? 150 : 220) * u,
            Background = look.OverlayShowBackground
                ? OverlayKit.CardBrush(Colors.Black, 0.2, 0.3)
                : Brushes.Transparent,
            BorderBrush = look.OverlayShowBackground
                ? new SolidColorBrush(OverlayLook.Border(look), OverlayLook.BackgroundOpacity(look, d.BackgroundOpacity))
                : Brushes.Transparent,
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = OverlayKit.AnimatableTransform(),
        };
        return card;
    }

    private Control Bar(GoalDesign d, double fraction, double before, Color fill, Color accent, double width, double u, CancellationToken token)
    {
        var thickness = d.BarThickness * u;
        var track = new Border
        {
            Width = width,
            Height = thickness,
            CornerRadius = new CornerRadius(thickness / 2),
            Background = new SolidColorBrush(Colors.White, 0.12),
            ClipToBounds = true,
        };
        var bar = new Border
        {
            Height = thickness,
            Width = width * before,
            HorizontalAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(thickness / 2),
            ClipToBounds = true,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                GradientStops = { new GradientStop(OverlayKit.WithAlpha(fill, 0.35), 0), new GradientStop(fill, 1) },
            },
        };
        track.Child = bar;

        if (d.BarShine && fraction > 0)
        {
            var shine = new Border
            {
                Width = 50 * u,
                HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = new TranslateTransform(),
                Background = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                    GradientStops =
                    {
                        new GradientStop(Colors.Transparent, 0),
                        new GradientStop(Color.FromArgb(140, 255, 255, 255), 0.5),
                        new GradientStop(Colors.Transparent, 1),
                    },
                },
            };
            bar.Child = shine;
            OverlayKit.Loop(shine, new Animation
            {
                Duration = TimeSpan.FromSeconds(2.4),
                IterationCount = IterationCount.Infinite,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(TranslateTransform.XProperty, -50 * u) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(TranslateTransform.XProperty, width) } },
                },
            });
        }

        if (Math.Abs(before - fraction) > 0.0001)
        {
            var grow = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(800),
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(WidthProperty, width * before) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(WidthProperty, width * fraction) } },
                },
            };
            _ = OverlayKit.RunAsync(grow, bar, token);
        }
        else
        {
            bar.Width = width * fraction;
        }

        return track;
    }

    private Control Ring(IReadOnlyList<GoalGiftInfo> gifts, GoalDesign d, double fraction, double before, Color fill, Color accent,
        double u, UiPreferences look, CancellationToken token)
    {
        var size = 104 * u;
        var stroke = d.BarThickness * u * 1.04;
        var ring = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center };
        ring.Children.Add(new Ellipse
        {
            Stroke = new SolidColorBrush(Colors.White, 0.12),
            StrokeThickness = stroke,
            Margin = new Thickness(stroke / 2),
        });
        var arc = new Arc
        {
            StartAngle = -90,
            SweepAngle = 360 * before,
            Stroke = new SolidColorBrush(fill),
            StrokeThickness = stroke,
            StrokeLineCap = PenLineCap.Round,
            Margin = new Thickness(stroke / 2),
            Effect = new DropShadowEffect { BlurRadius = 8, OffsetX = 0, OffsetY = 0, Color = OverlayKit.WithAlpha(fill, 0.6) },
        };
        ring.Children.Add(arc);
        if (Math.Abs(before - fraction) > 0.0001)
        {
            _ = OverlayKit.RunAsync(new Animation
            {
                Duration = TimeSpan.FromMilliseconds(800),
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Arc.SweepAngleProperty, 360 * before) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Arc.SweepAngleProperty, 360 * fraction) } },
                },
            }, arc, token);
        }
        else
        {
            arc.SweepAngle = 360 * fraction;
        }

        Control middle = d.ShowIcons && gifts.FirstOrDefault(g => g.ImagePath != null) is { } gift &&
                         GiftImageLoader.Load(gift.ImagePath) is { } bitmap
            ? new Image
            {
                Source = bitmap,
                Width = size * 0.52,
                Height = size * 0.52,
                Effect = new DropShadowEffect { OffsetY = 3, BlurRadius = 6, Opacity = 0.45, Color = Colors.Black },
            }
            : new TextBlock
            {
                Text = $"{Math.Round(fraction * 100)}%",
                FontSize = OverlayLook.NumberSize(look) * u * 0.3,
                FontWeight = FontWeight.Black,
                Foreground = new SolidColorBrush(OverlayLook.Number(look)),
            };
        middle.HorizontalAlignment = HorizontalAlignment.Center;
        middle.VerticalAlignment = VerticalAlignment.Center;
        ring.Children.Add(middle);
        return ring;
    }

    private static StackPanel Icons(IEnumerable<GoalGiftInfo> gifts, double size)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = size * 0.15 };
        foreach (var gift in gifts)
        {
            if (GiftImageLoader.Load(gift.ImagePath) is { } bitmap)
            {
                var image = new Image
                {
                    Source = bitmap,
                    Width = size,
                    Height = size,
                    Effect = new DropShadowEffect { OffsetY = 3, BlurRadius = 6, Opacity = 0.45, Color = Colors.Black },
                };
                ToolTip.SetTip(image, gift.Name);
                row.Children.Add(image);
            }
            else
            {
                row.Children.Add(new TextBlock
                {
                    Text = gift.Name,
                    FontSize = Math.Max(11, size * 0.32),
                    Foreground = Brushes.Gray,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
        }

        return row;
    }

    private IReadOnlyList<GoalGiftInfo> Gifts(GoalSnapshot goal)
    {
        var list = new List<GoalGiftInfo>();
        foreach (var key in goal.Keys.Where(k => !string.IsNullOrWhiteSpace(k)))
        {
            GoalGiftInfo? info;
            try
            {
                info = _state?.Lookup?.Invoke(key);
            }
            catch (Exception)
            {
                info = null;
            }

            var shown = info ?? new GoalGiftInfo(key, null);
            if (!list.Any(g => string.Equals(g.Name, shown.Name, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(shown);
            }
        }

        return list;
    }

    private void Celebrate(string id, GoalDesign d)
    {
        if (!_cards.TryGetValue(id, out var card))
        {
            return;
        }

        var u = Unit;
        var accent = Accent;
        var token = _life.Token;
        var border = card.BorderBrush;
        var shadow = card.BoxShadow;
        card.BorderBrush = new SolidColorBrush(accent);
        card.BoxShadow = OverlayKit.Glow(accent, u);
        if (card.Tag is TextBlock count)
        {
            _ = OverlayKit.RunAsync(OverlayKit.Scale(TimeSpan.FromMilliseconds(500), 3, new BackEaseOut(), (0, 1.35), (1, 1)), count, token);
        }

        DispatcherTimer.RunOnce(() =>
        {
            card.BorderBrush = border;
            card.BoxShadow = shadow;
        }, TimeSpan.FromSeconds(3));

        if (d.Celebrate == GoalDesign.CelebrateConfetti &&
            card.TranslatePoint(new Point(card.Bounds.Width / 2, card.Bounds.Height / 2), _effects) is { } origin)
        {
            OverlayKit.Confetti(_effects, origin, accent, u, token);
        }
    }
}
