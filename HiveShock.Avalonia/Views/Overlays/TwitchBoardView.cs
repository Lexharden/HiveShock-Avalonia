using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using HiveShock.Avalonia.Services;
using HiveShock.Avalonia.Themes;
using HiveShock.Overlays;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>
/// Panel de Twitch: meta de bits (barra que se llena animada y celebra al completarse), top de bits y últimos canjes
/// de puntos. Lo usan la ventana para OBS y la vista previa; mismas reglas que la web (<see cref="TwitchBoardDesign"/>).
/// </summary>
public sealed class TwitchBoardView : Grid
{
    public static readonly StyledProperty<TwitchBoardPreview?> PreviewProperty =
        AvaloniaProperty.Register<TwitchBoardView, TwitchBoardPreview?>(nameof(Preview));

    public TwitchBoardPreview? Preview
    {
        get => GetValue(PreviewProperty);
        set => SetValue(PreviewProperty, value);
    }

    private static readonly CultureInfo Numbers = CultureInfo.InvariantCulture;
    private static readonly Color[] Medals = [Color.Parse("#F0C23B"), Color.Parse("#C9CFD8"), Color.Parse("#D58A52")];

    private readonly Border _box = new();
    private readonly StackPanel _blocks = new();
    private readonly Canvas _effects = OverlayKit.EffectsLayer();
    private CancellationTokenSource _life = new();
    private TwitchBoardPreview? _state;
    private int? _lastTotal;
    private HashSet<string>? _seenTop;
    private HashSet<string>? _seenRedeems;

    /// <summary>Filas de la tabla de efectos que se pintaron, para iluminar la que alguien active.</summary>
    private readonly List<(TwitchMenuItem Item, Border Row)> _menuRows = [];

    public TwitchBoardView()
    {
        _box.Child = _blocks;
        Children.Add(_box);
        Children.Add(_effects);
        AttachedToVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged += OnThemeChanged;
            Render();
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
        if (change.Property == PreviewProperty && change.NewValue is TwitchBoardPreview preview)
        {
            Apply(preview);
        }
    }

    public void Apply(TwitchBoardPreview preview)
    {
        _state = preview;
        Render();
    }

    private void OnThemeChanged(AppTheme _) => Render();

    private void Cancel()
    {
        _life.Cancel();
        _life.Dispose();
        _life = new CancellationTokenSource();
    }

    private void Render()
    {
        if (_state is not { } st || VisualRoot == null)
        {
            return;
        }

        Cancel();
        _effects.Children.Clear();
        var d = st.Design.Normalized();
        var tally = st.Tally.Normalized();
        var look = st.Look;
        var u = Math.Clamp(st.Scale, 0.5, 3.0) / 1.5;
        var accent = OverlayLook.Parse(d.Accent, Color.Parse(TwitchAlertDesign.TwitchPurple));
        var boxed = look.OverlayShowBackground;
        var opacity = OverlayLook.BackgroundOpacity(look, d.BackgroundOpacity);
        var token = _life.Token;
        Opacity = d.Opacity;

        _box.Margin = new Thickness(8 * u);
        _box.HorizontalAlignment = OverlayLook.AlignCenter(look) ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        _box.VerticalAlignment = VerticalAlignment.Top;
        _box.Padding = new Thickness(boxed ? 14 * u : 4 * u);
        _box.CornerRadius = new CornerRadius(18 * u);
        _box.Background = boxed ? OverlayKit.CardBrush(OverlayLook.Card(look), opacity, 0.08) : Brushes.Transparent;
        _box.BorderThickness = new Thickness(boxed ? 1 : 0);
        _box.BorderBrush = boxed ? new SolidColorBrush(OverlayLook.Border(look), opacity) : Brushes.Transparent;
        _box.BoxShadow = boxed ? OverlayKit.Shadow(u) : default;

        _blocks.Children.Clear();
        _blocks.Orientation = d.Layout == TwitchBoardDesign.LayoutRow ? Orientation.Horizontal : Orientation.Vertical;
        _blocks.Spacing = 14 * u;

        Border? goal = null;
        TextBlock? goalNumber = null;
        if (d.ShowGoal)
        {
            (goal, goalNumber) = GoalBlock(d, tally, look, accent, opacity, u, token);
            _blocks.Children.Add(goal);
        }

        if (d.ShowTop)
        {
            _blocks.Children.Add(TopBlock(d, tally, look, accent, opacity, u, token));
        }

        if (d.ShowRedeems)
        {
            _blocks.Children.Add(RedeemBlock(d, tally, look, accent, opacity, u, token));
        }

        _menuRows.Clear();
        var menu = TwitchEffectMenu.Visible(st.Menu ?? [], d);
        if (d.ShowMenu && menu.Count > 0)
        {
            // Lo primero del panel: qué hace cada cosa.
            _blocks.Children.Insert(0, MenuBlock(d, menu, look, accent, opacity, u));
        }

        if (_blocks.Children.Count == 0)
        {
            _blocks.Children.Add(Muted("Activa algún bloque del panel de Twitch.", look, u));
        }

        var before = _lastTotal;
        _lastTotal = tally.BitsTotal;
        if (goal != null && before is { } was && d.JustCompleted(was, tally.BitsTotal) && d.Celebrate != GoalDesign.CelebrateNone)
        {
            Dispatcher.UIThread.Post(() => Celebrate(goal, goalNumber, d, accent, u, token), DispatcherPriority.Background);
        }
    }

    // ------------------------------------------------------------------ bloques

    private Border Block(UiPreferences look, double opacity, double u) => new()
    {
        Padding = new Thickness(14 * u, 12 * u),
        CornerRadius = new CornerRadius(14 * u),
        BorderThickness = new Thickness(look.OverlayShowBackground ? 1 : 0),
        MinWidth = 240 * u,
        Background = look.OverlayShowBackground ? OverlayKit.CardBrush(Colors.Black, 0.2, 0.3) : Brushes.Transparent,
        BorderBrush = look.OverlayShowBackground ? new SolidColorBrush(OverlayLook.Border(look), opacity) : Brushes.Transparent,
    };

    private static Control Title(string text, Geometry? icon, Control? custom, Color accent, UiPreferences look, double u)
    {
        var size = OverlayLook.TitleSize(look) * u;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 * u };
        row.Children.Add(custom ?? OverlayKit.Icon(icon!, size * 1.15, accent));
        row.Children.Add(new TextBlock
        {
            Text = text.ToUpperInvariant(),
            FontSize = size,
            FontWeight = FontWeight.ExtraBold,
            LetterSpacing = size * 0.06,
            Foreground = new SolidColorBrush(OverlayLook.Title(look)),
            VerticalAlignment = VerticalAlignment.Center,
        });
        return row;
    }

    private (Border Block, TextBlock Number) GoalBlock(
        TwitchBoardDesign d, TwitchTally tally, UiPreferences look, Color accent, double opacity, double u, CancellationToken token)
    {
        var total = tally.BitsTotal;
        var barColor = OverlayLook.Parse(d.BarColor(total), accent);
        var body = new StackPanel { Spacing = 8 * u };
        body.Children.Add(Title(d.GoalTitle, null, OverlayKit.GemIcon(OverlayLook.TitleSize(look) * u * 1.15, accent), accent, look, u));

        var nums = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 * u };
        var number = new TextBlock
        {
            Text = d.Progress(total),
            FontSize = OverlayLook.NumberSize(look) * u * 0.42,
            FontWeight = FontWeight.Black,
            Foreground = new SolidColorBrush(OverlayLook.Number(look)),
            VerticalAlignment = VerticalAlignment.Bottom,
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = OverlayKit.AnimatableTransform(),
            Effect = new DropShadowEffect { OffsetY = 2, BlurRadius = 8, Opacity = 0.45, Color = Colors.Black },
        };
        nums.Children.Add(number);
        nums.Children.Add(new TextBlock
        {
            Text = d.Percent(total) + "%",
            FontSize = OverlayLook.TitleSize(look) * u * 1.05,
            FontWeight = FontWeight.ExtraBold,
            Foreground = new SolidColorBrush(accent),
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 4 * u),
        });
        body.Children.Add(nums);

        var before = _lastTotal is { } was ? d.Fraction(was) : d.Fraction(total);
        body.Children.Add(Bar(d, d.Fraction(total), before, barColor, 260 * u, u, token));

        if (tally.LastCheerBits > 0 && tally.LastCheerUser.Length > 0)
        {
            var last = new TextBlock
            {
                FontSize = OverlayLook.TitleSize(look) * u * 0.85,
                Foreground = new SolidColorBrush(OverlayLook.Title(look)),
            };
            last.Inlines!.Add(new global::Avalonia.Controls.Documents.Run("Último: "));
            last.Inlines.Add(new global::Avalonia.Controls.Documents.Run(tally.LastCheerUser)
            {
                Foreground = new SolidColorBrush(OverlayLook.GiftText(look)),
                FontWeight = FontWeight.Bold,
            });
            last.Inlines.Add(new global::Avalonia.Controls.Documents.Run($" · {tally.LastCheerBits.ToString("N0", Numbers)} bits"));
            body.Children.Add(last);
        }

        var block = Block(look, opacity, u);
        block.Child = body;
        return (block, number);
    }

    private Border TopBlock(
        TwitchBoardDesign d, TwitchTally tally, UiPreferences look, Color accent, double opacity, double u, CancellationToken token)
    {
        var body = new StackPanel { Spacing = 8 * u };
        body.Children.Add(Title(d.TopTitle, OverlayKit.Trophy, null, accent, look, u));
        var list = new StackPanel { Spacing = 6 * u };
        var rows = tally.Top(d.TopCount);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (rows.Count == 0)
        {
            list.Children.Add(Muted("Aún no hay bits", look, u));
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var c = rows[i];
            var key = c.User + "|" + c.Bits;
            seen.Add(key);
            var row = Row(look, u);
            row.Children.Add(Rank(i, look, u));
            row.Children.Add(UserLabel(c.User, null, look, u));
            row.Children.Add(Value(c.Bits, true, accent, look, u));
            list.Children.Add(row);
            if (_seenTop != null && !_seenTop.Contains(key))
            {
                SlideIn(row, u, token);
            }
        }

        _seenTop = seen;
        body.Children.Add(list);
        var block = Block(look, opacity, u);
        block.Child = body;
        return block;
    }

    private Border RedeemBlock(
        TwitchBoardDesign d, TwitchTally tally, UiPreferences look, Color accent, double opacity, double u, CancellationToken token)
    {
        var body = new StackPanel { Spacing = 8 * u };
        body.Children.Add(Title(d.RedeemTitle, OverlayKit.Points, null, accent, look, u));
        var list = new StackPanel { Spacing = 6 * u };
        var rows = tally.Recent(d.RedeemCount);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (rows.Count == 0)
        {
            list.Children.Add(Muted("Aún no hay canjes", look, u));
        }

        foreach (var r in rows)
        {
            var key = $"{r.User}|{r.Reward}|{r.At.UtcTicks}";
            seen.Add(key);
            var row = Row(look, u);
            row.Children.Add(UserLabel(r.User, r.Reward, look, u));
            if (d.ShowCost && r.Cost > 0)
            {
                row.Children.Add(Value(r.Cost, false, accent, look, u));
            }

            list.Children.Add(row);
            if (_seenRedeems != null && !_seenRedeems.Contains(key))
            {
                SlideIn(row, u, token);
            }
        }

        _seenRedeems = seen;
        body.Children.Add(list);
        var block = Block(look, opacity, u);
        block.Child = body;
        return block;
    }

    /// <summary>Tabla de efectos: «500+ → Curar», «Hidratarse → Impulso».</summary>
    private Border MenuBlock(
        TwitchBoardDesign d, IReadOnlyList<TwitchMenuItem> items, UiPreferences look, Color accent, double opacity, double u)
    {
        var body = new StackPanel { Spacing = 8 * u };
        body.Children.Add(Title(d.MenuTitle, OverlayKit.Bolt, null, accent, look, u));
        var list = new StackPanel { Spacing = 2 * u };
        var size = OverlayLook.GiftNameSize(look) * u;
        foreach (var item in items)
        {
            var bits = item.Kind == TwitchOverlayKinds.Bits;
            var tone = bits ? Color.Parse(BitsTier.For(item.Amount).Color) : accent;
            var key = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 * u, VerticalAlignment = VerticalAlignment.Center };
            key.Children.Add(bits
                ? OverlayKit.GemIcon(size * 1.05, tone)
                : new global::Avalonia.Controls.Shapes.Path
                {
                    Data = OverlayKit.Points, Fill = new SolidColorBrush(tone), Stretch = Stretch.Uniform, Width = size, Height = size,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            key.Children.Add(new TextBlock
            {
                Text = bits ? item.Amount.ToString("N0", Numbers) + "+" : item.Title,
                FontSize = size,
                FontWeight = FontWeight.Black,
                Foreground = new SolidColorBrush(bits ? tone : OverlayLook.GiftText(look)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 170 * u,
                VerticalAlignment = VerticalAlignment.Center,
            });
            var line = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"), ColumnSpacing = 8 * u };
            key.MinWidth = bits ? 74 * u : 0;
            line.Children.Add(key);
            var arrow = new TextBlock
            {
                Text = "→",
                FontSize = size,
                Foreground = new SolidColorBrush(OverlayLook.Title(look), 0.7),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(arrow, 1);
            line.Children.Add(arrow);
            var effect = new TextBlock
            {
                Text = item.Effect,
                FontSize = size,
                FontWeight = FontWeight.Bold,
                Foreground = new SolidColorBrush(OverlayLook.GiftText(look)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 280 * u,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(effect, 2);
            line.Children.Add(effect);
            var row = new Border
            {
                Child = line,
                Padding = new Thickness(6 * u, 4 * u),
                Margin = new Thickness(-6 * u, 0),
                CornerRadius = new CornerRadius(10 * u),
                BorderThickness = new Thickness(2 * u),
                BorderBrush = Brushes.Transparent,
                Background = Brushes.Transparent,
                RenderTransformOrigin = RelativePoint.Center,
                RenderTransform = OverlayKit.AnimatableTransform(),
                Tag = tone,
            };
            _menuRows.Add((item, row));
            list.Children.Add(row);
        }

        body.Children.Add(list);
        var block = Block(look, opacity, u);
        block.Child = body;
        return block;
    }

    /// <summary>Ilumina unos segundos la fila de la tabla que acaba de activar alguien.</summary>
    public void Flash(TwitchMenuHit hit)
    {
        var match = TwitchEffectMenu.Match(_menuRows.Select(r => r.Item).ToList(), hit.Kind, hit.Amount, hit.Title);
        if (match == null)
        {
            return;
        }

        var row = _menuRows.First(r => ReferenceEquals(r.Item, match)).Row;
        var tone = row.Tag is Color c ? c : Color.Parse(TwitchAlertDesign.TwitchPurple);
        row.Background = new SolidColorBrush(tone, 0.28);
        row.BorderBrush = new SolidColorBrush(tone);
        var token = _life.Token;
        _ = OverlayKit.RunAsync(OverlayKit.Pop(1.05), row, token);
        DispatcherTimer.RunOnce(() =>
        {
            row.Background = Brushes.Transparent;
            row.BorderBrush = Brushes.Transparent;
        }, TimeSpan.FromSeconds(3.5));
    }

    // ------------------------------------------------------------------ piezas

    private static DockPanel Row(UiPreferences look, double u) => new()
    {
        LastChildFill = false,
        RenderTransformOrigin = RelativePoint.Center,
        RenderTransform = OverlayKit.AnimatableTransform(),
    };

    private static Control Rank(int index, UiPreferences look, double u)
    {
        var size = 26 * u;
        var color = index < Medals.Length ? Medals[index] : Color.FromArgb(140, 255, 255, 255);
        var badge = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(OverlayKit.Lighten(color, 0.35), 0), new GradientStop(color, 1) },
            },
            Margin = new Thickness(0, 0, 10 * u, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = (index + 1).ToString(Numbers),
                FontSize = OverlayLook.GiftNameSize(look) * u * 0.85,
                FontWeight = FontWeight.Black,
                Foreground = new SolidColorBrush(Color.Parse("#111111")),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        DockPanel.SetDock(badge, Dock.Left);
        return badge;
    }

    private static Control UserLabel(string user, string? reward, UiPreferences look, double u)
    {
        var text = new TextBlock
        {
            FontSize = OverlayLook.GiftNameSize(look) * u,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(OverlayLook.GiftText(look)),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 260 * u,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12 * u, 0),
        };
        text.Inlines!.Add(new global::Avalonia.Controls.Documents.Run(user));
        if (!string.IsNullOrEmpty(reward))
        {
            text.Inlines.Add(new global::Avalonia.Controls.Documents.Run(" · " + reward)
            {
                Foreground = new SolidColorBrush(OverlayLook.Title(look)),
                FontWeight = FontWeight.SemiBold,
            });
        }

        DockPanel.SetDock(text, Dock.Left);
        return text;
    }

    private static Control Value(int amount, bool bits, Color accent, UiPreferences look, double u)
    {
        var size = OverlayLook.GiftNameSize(look) * u;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 * u };
        row.Children.Add(bits
            ? OverlayKit.GemIcon(size, accent)
            : new global::Avalonia.Controls.Shapes.Path
            {
                Data = OverlayKit.Points, Fill = new SolidColorBrush(accent), Stretch = Stretch.Uniform, Width = size, Height = size,
            });
        row.Children.Add(new TextBlock
        {
            Text = amount.ToString("N0", Numbers),
            FontSize = size,
            FontWeight = FontWeight.Black,
            Foreground = new SolidColorBrush(accent),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var pill = new Border
        {
            Background = new SolidColorBrush(Colors.Black, 0.32),
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(6 * u, 1 * u, 9 * u, 1 * u),
            VerticalAlignment = VerticalAlignment.Center,
            Child = row,
        };
        DockPanel.SetDock(pill, Dock.Right);
        return pill;
    }

    private static TextBlock Muted(string text, UiPreferences look, double u) => new()
    {
        Text = text,
        FontSize = OverlayLook.TitleSize(look) * u * 0.85,
        Foreground = new SolidColorBrush(OverlayLook.Title(look), 0.8),
    };

    private static void SlideIn(Control row, double u, CancellationToken token) =>
        _ = OverlayKit.RunAsync(OverlayKit.Transition(GiftBoard.TransitionSlide, true, TimeSpan.FromMilliseconds(600), TimeSpan.Zero, u), row, token);

    private static Control Bar(TwitchBoardDesign d, double fraction, double before, Color fill, double width, double u, CancellationToken token)
    {
        var thickness = d.BarThickness * u;
        var track = new Border
        {
            Width = width,
            Height = thickness,
            HorizontalAlignment = HorizontalAlignment.Left,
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
            _ = OverlayKit.RunAsync(new Animation
            {
                Duration = TimeSpan.FromMilliseconds(900),
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(WidthProperty, width * before) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(WidthProperty, width * fraction) } },
                },
            }, bar, token);
        }
        else
        {
            bar.Width = width * fraction;
        }

        return track;
    }

    private void Celebrate(Border block, TextBlock? number, TwitchBoardDesign d, Color accent, double u, CancellationToken token)
    {
        if (token.IsCancellationRequested)
        {
            return;
        }

        var border = block.BorderBrush;
        var thickness = block.BorderThickness;
        block.BorderBrush = new SolidColorBrush(accent);
        block.BorderThickness = new Thickness(2);
        block.BoxShadow = OverlayKit.Glow(accent, u);
        if (number != null)
        {
            _ = OverlayKit.RunAsync(OverlayKit.Scale(TimeSpan.FromMilliseconds(500), 3, new BackEaseOut(), (0, 1.35), (1, 1)), number, token);
        }

        DispatcherTimer.RunOnce(() =>
        {
            block.BorderBrush = border;
            block.BorderThickness = thickness;
            block.BoxShadow = default;
        }, TimeSpan.FromSeconds(3));

        if (d.Celebrate == GoalDesign.CelebrateConfetti &&
            block.TranslatePoint(new Point(block.Bounds.Width / 2, block.Bounds.Height / 2), _effects) is { } origin)
        {
            OverlayKit.Confetti(_effects, origin, accent, u, token);
        }
    }
}
