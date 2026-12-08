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
using HiveShock.Overlays;
using HiveShock.Localization;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>
/// Panel de regalos en rejilla (filas × columnas) con rotación animada. Lo usan la ventana para OBS y la vista previa
/// de Inicio → Overlays, así que lo que se ve al configurarlo es exactamente lo que sale en directo.
/// Reglas de orden y paginación en <see cref="GiftBoard"/>; aquí solo se dibuja y se anima.
/// </summary>
public sealed class GiftBoardView : Border
{
    /// <summary>Para enlazar desde XAML (vista previa): cada valor nuevo redibuja el panel.</summary>
    public static readonly StyledProperty<GiftBoardPreview?> PreviewProperty =
        AvaloniaProperty.Register<GiftBoardView, GiftBoardPreview?>(nameof(Preview));

    /// <summary>Para enlazar desde XAML: cada petición nueva resalta ese regalo.</summary>
    public static readonly StyledProperty<GiftBoardHitRequest?> HitProperty =
        AvaloniaProperty.Register<GiftBoardView, GiftBoardHitRequest?>(nameof(Hit));

    public GiftBoardPreview? Preview
    {
        get => GetValue(PreviewProperty);
        set => SetValue(PreviewProperty, value);
    }

    public GiftBoardHitRequest? Hit
    {
        get => GetValue(HitProperty);
        set => SetValue(HitProperty, value);
    }

    private readonly StackPanel _stack = new() { Spacing = 10 };
    private readonly TextBlock _title = new() { FontWeight = FontWeight.Bold, LetterSpacing = 1.2, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _titleLeft = new() { Height = 2, CornerRadius = new CornerRadius(1), VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _titleRight = new() { Height = 2, CornerRadius = new CornerRadius(1), VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _titleRow = new() { Orientation = Orientation.Horizontal, Spacing = 10 };
    private readonly UniformGrid _grid = new();
    private readonly Border _progressTrack = new() { Height = 3, CornerRadius = new CornerRadius(2), ClipToBounds = true };
    private readonly Border _progressFill = new()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        RenderTransformOrigin = new RelativePoint(0, 0.5, RelativeUnit.Relative),
        RenderTransform = new ScaleTransform(0, 1),
    };
    private readonly TextBlock _empty = new TextBlock
    {
        TextWrapping = TextWrapping.Wrap,
        TextAlignment = TextAlignment.Center,
        MaxWidth = 320,
    }.Tr(TextBlock.TextProperty, "gift_board.empty");
    private readonly DispatcherTimer _rotateTimer = new();
    private readonly DispatcherTimer _hitTimer = new() { Interval = TimeSpan.FromSeconds(2.6) };

    private readonly List<Slot> _slots = [];
    private IReadOnlyList<GiftBoardItem> _items = [];
    private GiftBoardSettings _cfg = GiftBoardSettings.Default;
    private UiPreferences _look = new();
    private double _scale = 1;
    private int _page;
    private int _slotCursor;
    private int _itemCursor;
    private bool _busy;
    private int _generation;
    private CancellationTokenSource _life = new();
    private Border? _hitCard;

    public GiftBoardView()
    {
        _progressTrack.Child = _progressFill;
        _titleRow.Children.Add(_titleLeft);
        _titleRow.Children.Add(_title);
        _titleRow.Children.Add(_titleRight);
        _stack.Children.Add(_titleRow);
        _stack.Children.Add(_grid);
        _stack.Children.Add(_progressTrack);
        Child = _stack;

        _rotateTimer.Tick += (_, _) =>
        {
            _rotateTimer.Stop();
            Tick();
        };
        _hitTimer.Tick += (_, _) =>
        {
            _hitTimer.Stop();
            ClearHit();
        };

        // Fuera de pantalla (pestaña oculta, ventana cerrada) no hay temporizadores ni animaciones vivas.
        DetachedFromVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            Stop();
        };
        AttachedToVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged += OnThemeChanged;
            Rebuild();
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PreviewProperty && change.NewValue is GiftBoardPreview preview)
        {
            Apply(preview.Items, preview.Settings, preview.Look, preview.Scale);
        }
        else if (change.Property == HitProperty && change.NewValue is GiftBoardHitRequest hit)
        {
            Highlight(hit.Name, hit.Id);
        }
    }

    private void OnThemeChanged(AppTheme _) => Rebuild();

    /// <summary>Dibuja de cero con los regalos, la distribución y el aspecto dados (y reinicia la rotación).</summary>
    public void Apply(IReadOnlyList<GiftBoardItem> items, GiftBoardSettings settings, UiPreferences look, double scale)
    {
        _items = items;
        _cfg = settings.Normalized();
        _look = look;
        _scale = Math.Clamp(scale, 0.5, 3.0);
        Rebuild();
    }

    /// <summary>Vuelve a pintar con lo último que se recibió (cambio de tema).</summary>
    public void Repaint() => Rebuild();

    /// <summary>Llega ese regalo: resalta su tarjeta y, si no se ve, salta a donde está.</summary>
    public async void Highlight(string giftName, string? giftId)
    {
        var index = -1;
        for (var i = 0; i < _items.Count; i++)
        {
            if (_items[i].Matches(giftName, giftId))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return;
        }

        var visible = _slots.FindIndex(s => s.Index == index);
        if (visible >= 0)
        {
            Flash(visible);
            return;
        }

        if (!_cfg.JumpToHit || _busy || !GiftBoard.Rotates(_items.Count, _cfg))
        {
            return;
        }

        var gen = _generation;
        if (_cfg.RotateMode == GiftBoard.RotateSlot)
        {
            var target = _slotCursor++ % _slots.Count;
            await SwapSlotAsync(target, index);
            if (gen == _generation)
            {
                Flash(target);
            }
        }
        else
        {
            var page = GiftBoard.PageOf(index, _cfg);
            await ShowPageAsync(page);
            if (gen == _generation)
            {
                Flash(index - page * _cfg.PageSize);
            }
        }
    }

    public void Stop()
    {
        _generation++;
        _rotateTimer.Stop();
        _hitTimer.Stop();
        _life.Cancel();
        _life.Dispose();
        _life = new CancellationTokenSource();
        _busy = false;
    }

    // ------------------------------------------------------------------ construcción

    /// <summary>Factor de tamaño: la escala 1.5 de la app equivale a los píxeles «tal cual» (como en la web).</summary>
    private double U => _scale / 1.5;

    private Color Accent => OverlayLook.Parse(_cfg.AccentColor, ThemeManager.OverlayAccent(ThemeManager.Current));

    private bool ShowBackground => _look.OverlayShowBackground;

    private TimeSpan TransitionTime =>
        _cfg.Transition == GiftBoard.TransitionNone ? TimeSpan.Zero : TimeSpan.FromMilliseconds(_cfg.TransitionMs);

    private TimeSpan StaggerStep(int count) =>
        _cfg.Stagger && count > 1
            ? TimeSpan.FromMilliseconds(Math.Min(90, TransitionTime.TotalMilliseconds * 0.6 / count))
            : TimeSpan.Zero;

    private void Rebuild()
    {
        Stop();
        _slots.Clear();
        _grid.Children.Clear();
        _hitCard = null;
        _page = 0;
        _slotCursor = 0;

        var s = U;
        var accent = Accent;
        var opacity = OverlayLook.BackgroundOpacity(_look, _cfg.BackgroundOpacity);
        var boxed = ShowBackground && _cfg.CardStyle != GiftBoard.StyleIcon;
        Opacity = _cfg.Opacity;

        Padding = boxed ? new Thickness(14 * s) : new Thickness(4 * s);
        Margin = new Thickness(8 * s);
        CornerRadius = new CornerRadius((_cfg.CornerRadius + 6) * s);
        BorderThickness = new Thickness(boxed ? 1 : 0);
        Background = boxed ? new SolidColorBrush(OverlayLook.Card(_look), opacity) : Brushes.Transparent;
        BorderBrush = boxed ? new SolidColorBrush(OverlayLook.Border(_look), opacity) : Brushes.Transparent;
        BoxShadow = boxed ? new BoxShadows(new BoxShadow { OffsetY = 10, Blur = 34, Color = Color.FromArgb(90, 0, 0, 0) }) : default;

        var align = OverlayLook.AlignCenter(_look) ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        _stack.Spacing = _cfg.Gap * 1.2 * s;
        _title.Text = OverlayLook.GiftsHeading(_look).ToUpperInvariant();
        _title.FontSize = OverlayLook.TitleSize(_look) * s;
        _title.Foreground = new SolidColorBrush(OverlayLook.Title(_look));
        _titleRow.IsVisible = _look.ShowGiftsOverlayTitle;
        _titleRow.HorizontalAlignment = align;
        _titleLeft.Width = _titleRight.Width = 22 * s;
        _titleLeft.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Colors.Transparent, 0), new GradientStop(accent, 1) },
        };
        _titleRight.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
            GradientStops = { new GradientStop(accent, 0), new GradientStop(Colors.Transparent, 1) },
        };
        _grid.HorizontalAlignment = align;

        _stack.Children.Remove(_empty);
        if (_items.Count == 0)
        {
            _grid.IsVisible = false;
            _progressTrack.IsVisible = false;
            _empty.FontSize = Math.Max(11, OverlayLook.TitleSize(_look) - 2);
            _empty.Foreground = new SolidColorBrush(OverlayLook.Title(_look));
            _stack.Children.Add(_empty);
            return;
        }

        var count = GiftBoard.SlotCount(_items.Count, _cfg);
        _grid.IsVisible = true;
        _grid.Columns = Math.Min(_cfg.Columns, count);
        _grid.RowSpacing = _cfg.Gap * s;
        _grid.ColumnSpacing = _cfg.Gap * s;

        var step = StaggerStep(count);
        for (var k = 0; k < count; k++)
        {
            var slot = new Slot();
            _slots.Add(slot);
            _grid.Children.Add(slot.Host);
            Fill(slot, k, step * k);
        }

        _itemCursor = count;
        _progressTrack.IsVisible = GiftBoard.Rotates(_items.Count, _cfg) && _cfg.ShowProgress;
        _progressTrack.Height = Math.Max(2, 3 * s);
        _progressTrack.Background = new SolidColorBrush(Colors.White, 0.12);
        _progressFill.Background = new SolidColorBrush(accent);
        Schedule();
    }

    private void Fill(Slot slot, int index, TimeSpan delay)
    {
        slot.Index = index;
        if (index < 0 || index >= _items.Count)
        {
            slot.Index = -1;
            slot.Host.Child = null;
            slot.Host.Opacity = 0;
            return;
        }

        slot.Host.Opacity = 1;
        slot.Host.Child = BuildCard(_items[index], index);
        if (TransitionTime > TimeSpan.Zero)
        {
            _ = RunAsync(TransitionAnimation(enter: true, delay), slot.Host);
        }
    }

    private Border BuildCard(GiftBoardItem gift, int index)
    {
        var s = U;
        var style = _cfg.CardStyle;
        var imageSize = _cfg.ImageSize * s;
        var nameSize = OverlayLook.GiftNameSize(_look) * s;
        var accent = Accent;

        // Imagen con un halo del color de acento detrás.
        var pic = new Panel { Width = imageSize, Height = imageSize };
        pic.Children.Add(new Ellipse
        {
            Margin = new Thickness(-imageSize * 0.16),
            Fill = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(72, accent.R, accent.G, accent.B), 0),
                    new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 0.66),
                },
            },
        });

        Control picture = GiftImageLoader.Load(gift.ImagePath) is { } bitmap
            ? new Image { Source = bitmap, Stretch = Stretch.Uniform }
            : new TextBlock
            {
                Text = "🎁",
                FontSize = imageSize * 0.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        picture.Effect = new DropShadowEffect { OffsetY = 4, BlurRadius = 8, Color = Color.FromArgb(115, 0, 0, 0) };
        picture.RenderTransform = new TranslateTransform();
        pic.Children.Add(picture);
        if (_cfg.IdleFloat)
        {
            // Los bucles infinitos no admiten RunAsync: van como animación de estilo, que además se pausa sola
            // cuando el control no se ve y muere con él.
            var phase = TimeSpan.FromMilliseconds(index * 450 % 3200);
            OverlayKit.Loop(picture, OverlayKit.Float(imageSize * 0.07, phase));
        }

        var name = new TextBlock
        {
            Text = gift.Label,
            FontSize = nameSize,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(OverlayLook.GiftText(_look)),
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 2,
            MaxWidth = Math.Max(imageSize * 2.4, 90 * s),
            TextAlignment = style == GiftBoard.StyleRow ? TextAlignment.Left : TextAlignment.Center,
            HorizontalAlignment = style == GiftBoard.StyleRow ? HorizontalAlignment.Left : HorizontalAlignment.Center,
            Effect = new DropShadowEffect { OffsetY = 1, BlurRadius = 3, Color = Color.FromArgb(160, 0, 0, 0) },
        };

        var price = _cfg.ShowDiamonds && gift.Diamonds is > 0 ? BuildPrice(gift.Diamonds.Value, nameSize) : null;

        Control content;
        if (style == GiftBoard.StyleIcon)
        {
            var grid = new Grid();
            grid.Children.Add(pic);
            if (price != null)
            {
                price.HorizontalAlignment = HorizontalAlignment.Right;
                price.VerticalAlignment = VerticalAlignment.Bottom;
                price.Margin = new Thickness(0, 0, -4 * s, -4 * s);
                grid.Children.Add(price);
            }

            ToolTip.SetTip(grid, gift.Label);
            content = grid;
        }
        else
        {
            var meta = new StackPanel
            {
                Spacing = 3 * s,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = style == GiftBoard.StyleRow ? HorizontalAlignment.Left : HorizontalAlignment.Center,
            };
            if (_cfg.ShowNames)
            {
                meta.Children.Add(name);
            }

            if (price != null)
            {
                price.HorizontalAlignment = meta.HorizontalAlignment;
                meta.Children.Add(price);
            }

            var body = new StackPanel
            {
                Orientation = style == GiftBoard.StyleRow ? Orientation.Horizontal : Orientation.Vertical,
                Spacing = (style == GiftBoard.StyleRow ? 10 : 6) * s,
                HorizontalAlignment = style == GiftBoard.StyleRow ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            body.Children.Add(pic);
            if (meta.Children.Count > 0)
            {
                body.Children.Add(meta);
            }

            content = body;
        }

        var card = new Border
        {
            Child = content,
            CornerRadius = new CornerRadius(_cfg.CornerRadius * s),
            Padding = style == GiftBoard.StyleIcon ? new Thickness(8 * s) : new Thickness(12 * s, 10 * s),
            ClipToBounds = false,
            BorderThickness = new Thickness(2), // fijo: al resaltar solo cambia el color y la tarjeta no salta
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = OverlayKit.AnimatableTransform(),
        };
        PaintCard(card, false);
        return card;
    }

    private Border BuildPrice(int diamonds, double nameSize)
    {
        var size = nameSize * 0.78;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        row.Children.Add(new global::Avalonia.Controls.Shapes.Path
        {
            Data = OverlayKit.Diamond,
            Fill = new SolidColorBrush(Color.Parse("#7FE3FF")),
            Stretch = Stretch.Uniform,
            Width = size,
            Height = size,
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(new TextBlock
        {
            Text = diamonds.ToString("N0"),
            FontSize = size,
            FontWeight = FontWeight.ExtraBold,
            Foreground = new SolidColorBrush(Color.Parse("#7FE3FF")),
            VerticalAlignment = VerticalAlignment.Center,
        });
        return new Border
        {
            Child = row,
            Background = new SolidColorBrush(Color.FromArgb(82, 0, 0, 0)),
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(6, 1, 8, 1),
        };
    }

    private void PaintCard(Border card, bool hit)
    {
        var accent = Accent;
        var opacity = OverlayLook.BackgroundOpacity(_look, _cfg.BackgroundOpacity);
        if (hit)
        {
            card.BorderBrush = new SolidColorBrush(accent);
            card.Background = new SolidColorBrush(ThemeManager.OverlayHighlight(ThemeManager.Current), Math.Max(opacity, 0.85));
            card.BoxShadow = _cfg.HitEffect == GiftBoard.HitGlow
                ? new BoxShadows(new BoxShadow { Blur = 30 * U, Spread = 6 * U, Color = Color.FromArgb(150, accent.R, accent.G, accent.B) })
                : default;
            return;
        }

        card.BoxShadow = default;
        if (!ShowBackground)
        {
            card.Background = Brushes.Transparent;
            card.BorderBrush = Brushes.Transparent;
            return;
        }

        var baseColor = OverlayLook.Card(_look);
        card.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(OverlayKit.WithAlpha(OverlayKit.Lighten(baseColor, 0.10), opacity), 0),
                new GradientStop(OverlayKit.WithAlpha(baseColor, opacity), 0.46),
            },
        };
        card.BorderBrush = new SolidColorBrush(OverlayLook.Border(_look), opacity);
        card.BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 6, Blur = 18, Color = Color.FromArgb(80, 0, 0, 0) });
    }

    // ------------------------------------------------------------------ rotación

    private void Schedule()
    {
        _rotateTimer.Stop();
        if (!GiftBoard.Rotates(_items.Count, _cfg) || VisualRoot == null)
        {
            return;
        }

        _rotateTimer.Interval = TimeSpan.FromSeconds(_cfg.RotateSeconds);
        _rotateTimer.Start();
        if (_progressTrack.IsVisible)
        {
            var anim = new Animation
            {
                Duration = TimeSpan.FromSeconds(_cfg.RotateSeconds),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(ScaleTransform.ScaleXProperty, 0d) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1d) } },
                },
            };
            _ = RunAsync(anim, _progressFill);
        }
    }

    private async void Tick()
    {
        if (_busy)
        {
            Schedule();
            return;
        }

        if (_cfg.RotateMode == GiftBoard.RotateSlot)
        {
            var visible = _slots.Select(s => s.Index).ToList();
            if (GiftBoard.NextSlotSwap(visible, _items.Count, _slotCursor, _itemCursor) is { } swap)
            {
                _slotCursor++;
                _itemCursor = swap.Incoming + 1;
                await SwapSlotAsync(swap.Slot, swap.Incoming);
            }
        }
        else
        {
            await ShowPageAsync(_page + 1);
        }
    }

    private async Task ShowPageAsync(int page)
    {
        var pages = GiftBoard.PageCount(_items.Count, _cfg);
        _page = ((page % pages) + pages) % pages;
        var gen = _generation;
        _busy = true;
        await LeaveAsync(_slots);
        if (gen != _generation)
        {
            return;
        }

        ClearHit();
        var step = StaggerStep(_slots.Count);
        for (var k = 0; k < _slots.Count; k++)
        {
            var idx = _page * _cfg.PageSize + k;
            Fill(_slots[k], idx < _items.Count ? idx : -1, step * k);
        }

        _busy = false;
        Schedule();
    }

    private async Task SwapSlotAsync(int slotIndex, int itemIndex)
    {
        var gen = _generation;
        var slot = _slots[slotIndex];
        _busy = true;
        await LeaveAsync([slot]);
        if (gen != _generation)
        {
            return;
        }

        if (slot.Host.Child == _hitCard)
        {
            _hitCard = null;
        }

        Fill(slot, itemIndex, TimeSpan.Zero);
        _busy = false;
        Schedule();
    }

    private async Task LeaveAsync(IReadOnlyList<Slot> slots)
    {
        if (TransitionTime <= TimeSpan.Zero)
        {
            return;
        }

        var step = StaggerStep(slots.Count);
        var tasks = slots
            .Where(s => s.Index >= 0)
            .Select((s, k) => RunAsync(TransitionAnimation(enter: false, step * k), s.Host))
            .ToList();
        await Task.WhenAll(tasks);
    }

    // ------------------------------------------------------------------ resaltado

    private void Flash(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slots.Count || _slots[slotIndex].Host.Child is not Border card)
        {
            return;
        }

        ClearHit();
        _hitCard = card;
        PaintCard(card, true);
        switch (_cfg.HitEffect)
        {
            case GiftBoard.HitPulse:
                _ = RunAsync(OverlayKit.Pulse(), card);
                break;
            case GiftBoard.HitShake:
                _ = RunAsync(OverlayKit.Shake(), card);
                break;
        }

        _hitTimer.Stop();
        _hitTimer.Start();
    }

    private void ClearHit()
    {
        if (_hitCard != null)
        {
            PaintCard(_hitCard, false);
            _hitCard = null;
        }
    }

    // ------------------------------------------------------------------ animaciones (piezas comunes en OverlayKit)

    private Animation TransitionAnimation(bool enter, TimeSpan delay) =>
        OverlayKit.Transition(_cfg.Transition, enter, TransitionTime, delay, U);

    private Task RunAsync(Animation animation, Animatable target) => OverlayKit.RunAsync(animation, target, _life.Token);

    /// <summary>Un hueco de la rejilla: conserva su sitio aunque cambie el regalo que enseña.</summary>
    private sealed class Slot
    {
        public Border Host { get; } = new()
        {
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = new TransformGroup { Children = { new ScaleTransform(), new TranslateTransform() } },
        };

        public int Index { get; set; } = -1;
    }
}
