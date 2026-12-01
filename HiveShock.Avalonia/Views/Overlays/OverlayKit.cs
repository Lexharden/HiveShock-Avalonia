using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Styling;
using HiveShock.Overlays;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>
/// Piezas comunes de los overlays nativos (contador, metas, alertas, regalos): iconos, transiciones, efectos,
/// confeti y fondos. Mismos trazos y tiempos que la página web, para que se vean igual en las dos.
/// </summary>
public static class OverlayKit
{
    public static readonly Geometry Heart = Geometry.Parse(
        "M12,21 C12,21 3,15.5 2,10 C1.3,6.3 3.8,3.5 7,3.5 C9.2,3.5 11,5 12,6.6 C13,5 14.8,3.5 17,3.5 C20.2,3.5 22.7,6.3 22,10 C21,15.5 12,21 12,21 Z");

    public static readonly Geometry Skull = Geometry.Parse(
        "F0 M12,2 C6.5,2 3,5.8 3,10.5 C3,13.4 4.4,15.6 6.5,16.8 L6.5,20 C6.5,21.1 7.4,22 8.5,22 L15.5,22 C16.6,22 17.5,21.1 17.5,20 " +
        "L17.5,16.8 C19.6,15.6 21,13.4 21,10.5 C21,5.8 17.5,2 12,2 Z M8.5,9 C9.9,9 11,10.1 11,11.5 C11,12.9 9.9,14 8.5,14 " +
        "C7.1,14 6,12.9 6,11.5 C6,10.1 7.1,9 8.5,9 Z M15.5,9 C16.9,9 18,10.1 18,11.5 C18,12.9 16.9,14 15.5,14 C14.1,14 13,12.9 13,11.5 " +
        "C13,10.1 14.1,9 15.5,9 Z");

    public static readonly Geometry Star = Geometry.Parse(
        "M12,2 L14.9,8.6 L22,9.3 L16.6,14 L18.2,21 L12,17.3 L5.8,21 L7.4,14 L2,9.3 L9.1,8.6 Z");

    public static readonly Geometry GiftBox = Geometry.Parse(
        "M3,10 L21,10 L21,13 L3,13 Z M4.5,13 L19.5,13 L19.5,21 L4.5,21 Z M11,10 L13,10 L13,21 L11,21 Z " +
        "M12,10 C10,7 6,5.5 6,8 C6,9.5 9,10 12,10 C15,10 18,9.5 18,8 C18,5.5 14,7 12,10 Z");

    public static readonly Geometry Diamond = Geometry.Parse("M6,3 L18,3 L22,9 L12,21 L2,9 Z");

    /// <summary>Gema de bits (los mismos trazos que la página web).</summary>
    public static readonly Geometry Gem = Geometry.Parse("M12,2 L20.5,8.5 L12,22 L3.5,8.5 Z");

    /// <summary>Cara iluminada de la gema (se pinta encima en blanco translúcido).</summary>
    public static readonly Geometry GemShine = Geometry.Parse("M12,2 L12,9 L3.5,8.5 Z M12,9 L12,22 L3.5,8.5 Z");

    /// <summary>Cara en sombra de la gema.</summary>
    public static readonly Geometry GemShade = Geometry.Parse("M12,9 L20.5,8.5 L12,22 Z");

    /// <summary>Puntos del canal: un aro con un destello dentro.</summary>
    public static readonly Geometry Points = Geometry.Parse(
        "F0 M12,2 A10,10 0 1,1 11.99,2 Z M12,5.5 A6.5,6.5 0 1,0 12.01,5.5 Z " +
        "M12,8.2 L13.1,10.9 L15.8,12 L13.1,13.1 L12,15.8 L10.9,13.1 L8.2,12 L10.9,10.9 Z");

    /// <summary>Rayo: lo que lanza en el juego un evento (tabla y píldora de efectos de Twitch).</summary>
    public static readonly Geometry Bolt = Geometry.Parse("M13.5,2 L4.5,13.5 L11,13.5 L10,22 L19.5,10 L13,10 Z");

    public static readonly Geometry Trophy = Geometry.Parse(
        "F0 M7,3 L17,3 L17,5 L21,5 L21,8 C21,10.5 19.2,12.4 16.6,12.9 C15.9,14.6 14.4,15.8 13,16.1 L13,19 L17,19 L17,21 " +
        "L7,21 L7,19 L11,19 L11,16.1 C9.6,15.8 8.1,14.6 7.4,12.9 C4.8,12.4 3,10.5 3,8 L3,5 L7,5 Z M5,7 L5,8 C5,9.3 5.8,10.4 7,10.8 " +
        "L7,7 Z M17,7 L17,10.8 C18.2,10.4 19,9.3 19,8 L19,7 Z");

    public static readonly Color Danger = Color.Parse("#FF5A4F");
    public static readonly Color Success = Color.Parse("#7BE35A");
    public static readonly Color DiamondBlue = Color.Parse("#7FE3FF");

    private static readonly Color[] ConfettiColors =
        [Colors.White, Color.Parse("#FF4F9A"), Color.Parse("#25D9F5"), Color.Parse("#7BE35A"), Color.Parse("#FFD23F")];

    public static Geometry? IconGeometry(string name) => name switch
    {
        CounterDesign.IconHeart => Heart,
        CounterDesign.IconSkull => Skull,
        CounterDesign.IconStar => Star,
        "gift" => GiftBox,
        _ => null,
    };

    /// <summary>Icono vectorial con sombra, del tamaño y color dados.</summary>
    public static Control Icon(Geometry geometry, double size, Color color) => new global::Avalonia.Controls.Shapes.Path
    {
        Data = geometry,
        Fill = new SolidColorBrush(color),
        Stretch = Stretch.Uniform,
        Width = size,
        Height = size,
        Effect = new DropShadowEffect { OffsetY = 3, BlurRadius = 6, Color = Color.FromArgb(115, 0, 0, 0) },
    };

    public static Color Lighten(Color c, double amount) => Color.FromRgb(
        (byte)(c.R + (255 - c.R) * amount),
        (byte)(c.G + (255 - c.G) * amount),
        (byte)(c.B + (255 - c.B) * amount));

    public static Color WithAlpha(Color c, double opacity) =>
        Color.FromArgb((byte)Math.Round(255 * Math.Clamp(opacity, 0, 1)), c.R, c.G, c.B);

    /// <summary>Fondo de tarjeta: el color con un brillo arriba a la izquierda.</summary>
    public static IBrush CardBrush(Color color, double opacity, double shine = 0.10) => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(WithAlpha(Lighten(color, shine), opacity), 0),
            new GradientStop(WithAlpha(color, opacity), 0.46),
        },
    };

    /// <summary>Halo radial del color de acento (detrás de imágenes e iconos).</summary>
    public static IBrush Halo(Color accent, byte alpha = 72) => new RadialGradientBrush
    {
        GradientStops =
        {
            new GradientStop(Color.FromArgb(alpha, accent.R, accent.G, accent.B), 0),
            new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 0.66),
        },
    };

    public static BoxShadows Shadow(double unit) =>
        new(new BoxShadow { OffsetY = 10 * unit, Blur = 34 * unit, Color = Color.FromArgb(90, 0, 0, 0) });

    public static BoxShadows Glow(Color accent, double unit, byte alpha = 150) =>
        new(new BoxShadow { Blur = 30 * unit, Spread = 4 * unit, Color = Color.FromArgb(alpha, accent.R, accent.G, accent.B) });

    /// <summary>
    /// Entrada o salida de una tarjeta. El objetivo debe tener un <see cref="TransformGroup"/> con
    /// <see cref="ScaleTransform"/> y <see cref="TranslateTransform"/> (ver <see cref="AnimatableTransform"/>).
    /// </summary>
    public static Animation Transition(string transition, bool enter, TimeSpan duration, TimeSpan delay, double unit)
    {
        var hidden = new KeyFrame { Cue = new Cue(enter ? 0 : 1) };
        var shown = new KeyFrame { Cue = new Cue(enter ? 1 : 0) };
        hidden.Setters.Add(new Setter(Visual.OpacityProperty, 0d));
        shown.Setters.Add(new Setter(Visual.OpacityProperty, 1d));
        switch (transition)
        {
            case GiftBoard.TransitionSlide:
                hidden.Setters.Add(new Setter(TranslateTransform.YProperty, (enter ? 28d : -28d) * unit));
                shown.Setters.Add(new Setter(TranslateTransform.YProperty, 0d));
                break;
            case GiftBoard.TransitionZoom:
                hidden.Setters.Add(new Setter(ScaleTransform.ScaleXProperty, 0.55));
                hidden.Setters.Add(new Setter(ScaleTransform.ScaleYProperty, 0.55));
                shown.Setters.Add(new Setter(ScaleTransform.ScaleXProperty, 1d));
                shown.Setters.Add(new Setter(ScaleTransform.ScaleYProperty, 1d));
                break;
            case GiftBoard.TransitionFlip:
                // Sin 3D en Avalonia: se aplasta en horizontal, que en pantalla se lee como un giro de carta.
                hidden.Setters.Add(new Setter(ScaleTransform.ScaleXProperty, 0d));
                shown.Setters.Add(new Setter(ScaleTransform.ScaleXProperty, 1d));
                break;
        }

        return new Animation
        {
            Duration = duration,
            Delay = delay,
            FillMode = FillMode.Both,
            Easing = enter ? new BackEaseOut() : new CubicEaseIn(),
            Children = { enter ? hidden : shown, enter ? shown : hidden },
        };
    }

    /// <summary>Transformación lista para animar escala, giro y desplazamiento a la vez.</summary>
    public static TransformGroup AnimatableTransform() =>
        new() { Children = { new ScaleTransform(), new RotateTransform(), new TranslateTransform() } };

    public static Animation Scale(TimeSpan duration, int iterations, Easing easing, params (double Cue, double Scale)[] frames)
    {
        var anim = new Animation { Duration = duration, IterationCount = new IterationCount((ulong)iterations), Easing = easing };
        foreach (var (cue, scale) in frames)
        {
            anim.Children.Add(new KeyFrame
            {
                Cue = new Cue(cue),
                Setters = { new Setter(ScaleTransform.ScaleXProperty, scale), new Setter(ScaleTransform.ScaleYProperty, scale) },
            });
        }

        return anim;
    }

    public static Animation Pulse() =>
        Scale(TimeSpan.FromMilliseconds(550), 3, new SineEaseInOut(), (0, 1), (0.4, 1.12), (1, 1));

    public static Animation Pop(double from = 1.35) =>
        Scale(TimeSpan.FromMilliseconds(450), 1, new BackEaseOut(), (0, from), (1, 1));

    public static Animation Shake() => new()
    {
        Duration = TimeSpan.FromMilliseconds(500),
        IterationCount = new IterationCount(3),
        Children =
        {
            new KeyFrame { Cue = new Cue(0), Setters = { new Setter(RotateTransform.AngleProperty, 0d) } },
            new KeyFrame { Cue = new Cue(0.2), Setters = { new Setter(RotateTransform.AngleProperty, -6d) } },
            new KeyFrame { Cue = new Cue(0.4), Setters = { new Setter(RotateTransform.AngleProperty, 5d) } },
            new KeyFrame { Cue = new Cue(0.6), Setters = { new Setter(RotateTransform.AngleProperty, -4d) } },
            new KeyFrame { Cue = new Cue(0.8), Setters = { new Setter(RotateTransform.AngleProperty, 3d) } },
            new KeyFrame { Cue = new Cue(1), Setters = { new Setter(RotateTransform.AngleProperty, 0d) } },
        },
    };

    public static Animation Move(TimeSpan duration, Easing easing, FillMode fill, params (double Cue, double Y, double Opacity)[] frames)
    {
        var anim = new Animation { Duration = duration, Easing = easing, FillMode = fill };
        foreach (var (cue, y, opacity) in frames)
        {
            anim.Children.Add(new KeyFrame
            {
                Cue = new Cue(cue),
                Setters = { new Setter(TranslateTransform.YProperty, y), new Setter(Visual.OpacityProperty, opacity) },
            });
        }

        return anim;
    }

    /// <summary>Bucle infinito como animación de estilo: RunAsync no admite bucles y así muere con el control.</summary>
    public static void Loop(Control target, Animation animation) =>
        target.Styles.Add(new Style(x => x.Is<Control>()) { Animations = { animation } });

    public static Animation Float(double distance, TimeSpan delay) => new()
    {
        Duration = TimeSpan.FromSeconds(3.2),
        Delay = delay,
        IterationCount = IterationCount.Infinite,
        Easing = new SineEaseInOut(),
        Children =
        {
            new KeyFrame { Cue = new Cue(0), Setters = { new Setter(TranslateTransform.YProperty, 0d) } },
            new KeyFrame { Cue = new Cue(0.5), Setters = { new Setter(TranslateTransform.YProperty, -distance) } },
            new KeyFrame { Cue = new Cue(1), Setters = { new Setter(TranslateTransform.YProperty, 0d) } },
        },
    };

    public static Animation Heartbeat() => new()
    {
        Duration = TimeSpan.FromSeconds(1),
        IterationCount = IterationCount.Infinite,
        Children =
        {
            new KeyFrame { Cue = new Cue(0), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1d), new Setter(ScaleTransform.ScaleYProperty, 1d) } },
            new KeyFrame { Cue = new Cue(0.15), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1.22), new Setter(ScaleTransform.ScaleYProperty, 1.22) } },
            new KeyFrame { Cue = new Cue(0.3), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1d), new Setter(ScaleTransform.ScaleYProperty, 1d) } },
            new KeyFrame { Cue = new Cue(0.45), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1.14), new Setter(ScaleTransform.ScaleYProperty, 1.14) } },
            new KeyFrame { Cue = new Cue(1), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1d), new Setter(ScaleTransform.ScaleYProperty, 1d) } },
        },
    };

    /// <summary>Lanza una animación finita; si se cancela (se redibujó o se cerró) no pasa nada.</summary>
    public static async Task RunAsync(Animation animation, Animatable target, CancellationToken token)
    {
        try
        {
            await animation.RunAsync(target, token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Explosión de confeti desde <paramref name="origin"/> (en coordenadas de <paramref name="layer"/>).</summary>
    public static void Confetti(Canvas layer, Point origin, Color accent, double unit, CancellationToken token)
    {
        var random = Random.Shared;
        for (var i = 0; i < 46; i++)
        {
            var color = i % 6 == 0 ? accent : ConfettiColors[i % ConfettiColors.Length];
            var piece = new Border
            {
                Width = 8 * unit,
                Height = 12 * unit,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(color),
                Opacity = 0,
                RenderTransform = new TransformGroup { Children = { new RotateTransform(), new TranslateTransform() } },
            };
            Canvas.SetLeft(piece, origin.X);
            Canvas.SetTop(piece, origin.Y);
            layer.Children.Add(piece);

            var angle = random.NextDouble() * Math.PI * 2;
            var distance = (80 + random.NextDouble() * 220) * unit;
            var dx = Math.Cos(angle) * distance;
            var dy = Math.Sin(angle) * distance * 0.7 + 120 * unit * random.NextDouble();
            var spin = random.NextDouble() * 720 - 360;
            var anim = new Animation
            {
                Duration = TimeSpan.FromSeconds(1.1 + random.NextDouble() * 0.8),
                Delay = TimeSpan.FromSeconds(random.NextDouble() * 0.15),
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(Visual.OpacityProperty, 1d), new Setter(TranslateTransform.XProperty, 0d),
                            new Setter(TranslateTransform.YProperty, 0d), new Setter(RotateTransform.AngleProperty, 0d),
                        },
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(Visual.OpacityProperty, 0d), new Setter(TranslateTransform.XProperty, dx),
                            new Setter(TranslateTransform.YProperty, dy), new Setter(RotateTransform.AngleProperty, spin),
                        },
                    },
                },
            };
            _ = RunThenRemove(anim, piece, layer, token);
        }
    }

    private static async Task RunThenRemove(Animation animation, Control piece, Panel layer, CancellationToken token)
    {
        await RunAsync(animation, piece, token);
        layer.Children.Remove(piece);
    }

    /// <summary>Gema de bits con sus caras de luz y sombra, del color del nivel (como la de la página web).</summary>
    public static Control GemIcon(double size, Color color)
    {
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(new global::Avalonia.Controls.Shapes.Path { Data = Gem, Fill = new SolidColorBrush(color) });
        canvas.Children.Add(new global::Avalonia.Controls.Shapes.Path { Data = GemShine, Fill = new SolidColorBrush(Colors.White, 0.42) });
        canvas.Children.Add(new global::Avalonia.Controls.Shapes.Path { Data = GemShade, Fill = new SolidColorBrush(Colors.Black, 0.18) });
        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = canvas,
            Effect = new DropShadowEffect { OffsetY = 3, BlurRadius = 6, Color = Color.FromArgb(115, 0, 0, 0) },
        };
    }

    /// <summary>Capa encima del contenido donde vuela el confeti (no recibe ratón ni recorta).</summary>
    public static Canvas EffectsLayer() => new() { IsHitTestVisible = false, ClipToBounds = false };
}
