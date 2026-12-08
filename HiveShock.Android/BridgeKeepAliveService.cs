using System.Runtime.Versioning;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using HiveShock.Localization;
using HiveShock.Logging;
using HiveShock.Mobile;

namespace HiveShock.Android;

/// <summary>
/// Servicio en primer plano: notificación fija mientras hay sesión live, con «Pausar/Reanudar» y «Detener».
/// Android deja de matar el proceso al cambiar de app o apagar la pantalla.
/// </summary>
[Service(
    Name = "dev.yafel.hiveshock.BridgeKeepAliveService",
    Exported = false,
    ForegroundServiceType = ForegroundService.TypeDataSync)]
public sealed class BridgeKeepAliveService : Service
{
    public const string ChannelId = "hiveshock.live.v2";
    public const int NotificationId = 43000;

    /// <summary>Cota dura del wake lock: si algo impide liberarlo, no se queda encendido para siempre.</summary>
    private static readonly TimeSpan WakeLockTimeout = TimeSpan.FromHours(6);
    /// <summary>Renovar bastante antes de la cota para no dejar un hueco sin wake lock.</summary>
    private static readonly TimeSpan WakeLockRenewInterval = TimeSpan.FromMinutes(30);

    public const string ActionPause = "dev.yafel.hiveshock.PAUSE";
    public const string ActionResume = "dev.yafel.hiveshock.RESUME";
    public const string ActionStop = "dev.yafel.hiveshock.STOP";
    public const string ActionUpdate = "dev.yafel.hiveshock.UPDATE";

    /// <summary>Lo último que se pidió enseñar (sobrevive a que Android recree el servicio).</summary>
    /// <summary>Texto vacío = el predeterminado en el idioma de la app (se resuelve al construir la notificación).</summary>
    private static LiveNotificationState _state = new(false, "");

    private PowerManager.WakeLock? _wakeLock;

    /// <summary>
    /// Mantiene la wifi despierta con la pantalla apagada: sin ella, OBS en el PC pierde los overlays del teléfono
    /// (el wake lock solo mantiene la CPU).
    /// </summary>
    private global::Android.Net.Wifi.WifiManager.WifiLock? _wifiLock;
    private Handler? _renewHandler;
    private Action? _renewAction;

    public static void Start()
    {
        var context = global::Android.App.Application.Context;
        void Go()
        {
            var intent = new Intent(context, typeof(BridgeKeepAliveService));
            if (OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                context.StartForegroundService(intent);
            }
            else
            {
                context.StartService(intent);
            }
        }

        var main = Looper.MainLooper;
        if (main is null || main.IsCurrentThread)
        {
            Go();
            return;
        }

        new Handler(main).Post(Go);
    }

    /// <summary>Cambia el texto y las acciones de la notificación (pausa, ensayo) sin reiniciar nada.</summary>
    public static void Update(LiveNotificationState state)
    {
        _state = state;
        var context = global::Android.App.Application.Context;
        if (context.GetSystemService(NotificationService) is NotificationManager manager)
        {
            manager.Notify(NotificationId, BuildNotification(context));
        }
    }

    public static void Stop()
    {
        var context = global::Android.App.Application.Context;
        context.StopService(new Intent(context, typeof(BridgeKeepAliveService)));
    }

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        // Acciones de la notificación: se pasan a la UI, que decide (pausar, reanudar, detener el puente).
        switch (intent?.Action)
        {
            case ActionPause:
                MobileHost.RaiseNotificationAction("pause");
                return StartCommandResult.NotSticky;
            case ActionResume:
                MobileHost.RaiseNotificationAction("resume");
                return StartCommandResult.NotSticky;
            case ActionStop:
                MobileHost.RaiseNotificationAction("stop");
                return StartCommandResult.NotSticky;
        }

        EnsureChannel(this);
        var notification = BuildNotification(this);
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            StartForeground(NotificationId, notification, ForegroundService.TypeDataSync);
        }
        else
        {
            StartForeground(NotificationId, notification);
        }

        AcquireWakeLock();
        return StartCommandResult.NotSticky;
    }

    /// <summary>
    /// Android 15+ corta los servicios dataSync tras ~6 h. Si no paramos nosotros, el sistema lanza una
    /// excepción fatal (ForegroundServiceDidNotStopInTimeException). Se avisa y se cierra limpio.
    /// </summary>
    [SupportedOSPlatform("android35.0")]
    public override void OnTimeout(int startId, ForegroundService fgsType)
    {
        BridgeLog.Warn("Android cortó el servicio en segundo plano por límite de tiempo (6 h). Vuelve a pulsar Conectar.");
        StopForeground(StopForegroundFlags.Remove);
        StopSelf();
        // Sin servicio el proceso ya no está protegido: la UI da el directo por terminado en vez de seguir
        // diciendo «conectado» hasta que Android lo mate sin avisar.
        MobileHost.RaiseKeepAliveLost();
        base.OnTimeout(startId, fgsType);
    }

    public override void OnDestroy()
    {
        StopWakeLockRenewal();
        ReleaseWakeLock();
        base.OnDestroy();
    }

    private void AcquireWakeLock()
    {
        if (_wakeLock is null)
        {
            var pm = GetSystemService(PowerService) as PowerManager;
            _wakeLock = pm?.NewWakeLock(WakeLockFlags.Partial, "HiveShock:Bridge");
            _wakeLock?.SetReferenceCounted(false);
        }

        if (_wakeLock is null)
        {
            return;
        }

        // Con timeout: si por lo que sea nunca llega OnDestroy, el sistema lo suelta solo.
        _wakeLock.Acquire((long)WakeLockTimeout.TotalMilliseconds);
        StartWakeLockRenewal();
        AcquireWifiLock();
    }

    private void AcquireWifiLock()
    {
        try
        {
            if (_wifiLock is null)
            {
                var wifi = ApplicationContext?.GetSystemService(WifiService) as global::Android.Net.Wifi.WifiManager;
#pragma warning disable CA1422 // FullHighPerf está obsoleto desde API 29, donde se usa FullLowLatency.
                var mode = OperatingSystem.IsAndroidVersionAtLeast(29)
                    ? global::Android.Net.WifiMode.FullLowLatency
                    : global::Android.Net.WifiMode.FullHighPerf;
#pragma warning restore CA1422
                _wifiLock = wifi?.CreateWifiLock(mode, "HiveShock:Overlays");
                _wifiLock?.SetReferenceCounted(false);
            }

            if (_wifiLock is { IsHeld: false })
            {
                _wifiLock.Acquire();
            }
        }
        catch (Exception ex)
        {
            BridgeLog.Warn($"Wifi en segundo plano: {ex.Message}");
        }
    }

    /// <summary>Vuelve a pedir el wake lock antes de que caduque, mientras el servicio siga vivo.</summary>
    private void StartWakeLockRenewal()
    {
        _renewHandler ??= new Handler(Looper.MainLooper!);
        _renewAction ??= () =>
        {
            if (_wakeLock is { } wakeLock)
            {
                wakeLock.Acquire((long)WakeLockTimeout.TotalMilliseconds);
            }

            _renewHandler?.PostDelayed(_renewAction!, (long)WakeLockRenewInterval.TotalMilliseconds);
        };

        _renewHandler.RemoveCallbacks(_renewAction);
        _renewHandler.PostDelayed(_renewAction, (long)WakeLockRenewInterval.TotalMilliseconds);
    }

    private void StopWakeLockRenewal()
    {
        if (_renewHandler != null && _renewAction != null)
        {
            _renewHandler.RemoveCallbacks(_renewAction);
        }
    }

    private void ReleaseWakeLock()
    {
        if (_wakeLock is { IsHeld: true })
        {
            _wakeLock.Release();
        }

        _wakeLock = null;
        if (_wifiLock is { IsHeld: true })
        {
            _wifiLock.Release();
        }

        _wifiLock = null;
    }

    private static void EnsureChannel(Context context)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            return;
        }

        var manager = (NotificationManager?)context.GetSystemService(NotificationService);
        if (manager is null)
        {
            return;
        }

        var channel = new NotificationChannel(ChannelId, Loc.T("android.channel_name"), NotificationImportance.Default)
        {
            Description = Loc.T("android.channel_description"),
            LockscreenVisibility = NotificationVisibility.Public,
        };
        channel.SetShowBadge(true);
        channel.EnableVibration(false);
        channel.SetSound(null, null);
        manager.CreateNotificationChannel(channel);
    }

    private static Notification BuildNotification(Context context)
    {
        var launch = new Intent(context, typeof(MainActivity));
        launch.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ReorderToFront);
        var pendingFlags = PendingIntentFlags.UpdateCurrent;
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            pendingFlags |= PendingIntentFlags.Immutable;
        }

        var pending = PendingIntent.GetActivity(context, 0, launch, pendingFlags);

        var builder = OperatingSystem.IsAndroidVersionAtLeast(26)
            ? new Notification.Builder(context, ChannelId)
            : new Notification.Builder(context);

        var state = _state;
        builder
            .SetContentTitle(state.Paused ? Loc.T("android.title_paused") : Loc.T("android.title_live"))
            .SetContentText(state.Text.Length > 0 ? state.Text : Loc.T("mobile.ui.directo_activo_toca_para_volver"))
            .SetSmallIcon(Resource.Drawable.icon)
            .SetLargeIcon(global::Android.Graphics.BitmapFactory.DecodeResource(context.Resources, Resource.Drawable.icon))
            .SetColor(unchecked((int)0xFFEBA00A))
            .SetOngoing(true)
            .SetOnlyAlertOnce(true)
            .SetShowWhen(true)
            .SetUsesChronometer(true)
            .SetContentIntent(pending)
            .SetCategory(Notification.CategoryService)
            .SetVisibility(NotificationVisibility.Public);

        builder.AddAction(Action(context, state.Paused ? ActionResume : ActionPause, state.Paused ? Loc.T("android.resume") : Loc.T("android.pause"), 1));
        builder.AddAction(Action(context, ActionStop, Loc.T("android.stop"), 2));

        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            builder.SetForegroundServiceBehavior((int)NotificationForegroundService.Immediate);
        }

        return builder.Build();
    }

    private static Notification.Action Action(Context context, string action, string title, int requestCode)
    {
        var intent = new Intent(context, typeof(BridgeKeepAliveService));
        intent.SetAction(action);
        var flags = PendingIntentFlags.UpdateCurrent;
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            flags |= PendingIntentFlags.Immutable;
        }

        // Al servicio que ya corre: no arranca otro (StartService normal; está en primer plano).
        var pending = PendingIntent.GetService(context, requestCode, intent, flags);
#pragma warning disable CA1422 // El constructor con Icon solo existe desde API 23; este sirve en todas.
        return new Notification.Action.Builder(0, title, pending).Build();
#pragma warning restore CA1422
    }
}
