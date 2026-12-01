using System.Net.Sockets;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Configuration;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>
/// Inicio · conexión con el juego: a qué equipo se mandan los efectos. Por defecto este mismo (127.0.0.1); se puede
/// apuntar a otra IP o nombre de equipo (el juego en otro PC de la red). Se guarda en el .env y no lo pisa cambiar de juego.
/// </summary>
public sealed partial class StudioViewModel
{
    [ObservableProperty] private string _gameHostText = "127.0.0.1";
    [ObservableProperty] private string _gameHostStatus = "";
    [ObservableProperty] private bool _gameHostOk;
    [ObservableProperty] private bool _gameHostWarn;
    [ObservableProperty] private bool _testingGameHost;

    /// <summary>Puerto del juego (lo pone el perfil).</summary>
    public int GamePort => _shell.Runtime.Options.GamePort;

    public bool GameHostIsLocal => BridgeOptions.IsLocalHost(_shell.Runtime.Options.GameHost);

    /// <summary>Lo guardado no es lo escrito: hay cambios sin guardar.</summary>
    public bool GameHostDirty => Clean(GameHostText) != _shell.Runtime.Options.GameHost;

    public string GameHostSummary => GameHostIsLocal
        ? $"Los efectos van a este equipo (127.0.0.1:{GamePort})."
        : $"Los efectos van a {_shell.Runtime.Options.GameHost}:{GamePort}.";

    partial void OnGameHostTextChanged(string value)
    {
        OnPropertyChanged(nameof(GameHostDirty));
        GameHostOk = false;
        GameHostWarn = false;
        GameHostStatus = "";
    }

    /// <summary>Vuelve a leer el host guardado (al arrancar y al cambiar de juego).</summary>
    public void LoadGameHost()
    {
        GameHostText = _shell.Runtime.Options.GameHost;
        NotifyGameHost();
    }

    private void NotifyGameHost()
    {
        OnPropertyChanged(nameof(GamePort));
        OnPropertyChanged(nameof(GameHostIsLocal));
        OnPropertyChanged(nameof(GameHostDirty));
        OnPropertyChanged(nameof(GameHostSummary));
    }

    private static string Clean(string? host)
    {
        var value = (host ?? "").Trim();
        return value.Length == 0 ? "127.0.0.1" : value;
    }

    /// <summary>Una IP (v4 o v6) o un nombre de equipo válido, sin esquema, puerto ni ruta.</summary>
    private static bool IsValidHost(string host) => Uri.CheckHostName(host) != UriHostNameType.Unknown;

    [RelayCommand]
    private void ApplyGameHost()
    {
        var host = Clean(GameHostText);
        if (!IsValidHost(host))
        {
            GameHostWarn = true;
            GameHostOk = false;
            GameHostStatus = "Escribe solo la IP (por ejemplo 192.168.1.50) o el nombre del equipo, sin http:// ni puerto.";
            return;
        }

        try
        {
            _shell.Runtime.SaveGameHost(host);
        }
        catch (Exception ex)
        {
            GameHostWarn = true;
            GameHostStatus = $"No se pudo guardar: {ex.Message}";
            return;
        }

        GameHostText = host;
        NotifyGameHost();
        GameHostWarn = false;
        GameHostOk = true;
        GameHostStatus = _shell.Runtime.IsRunning
            ? "Guardado. Se usa en la próxima conexión con el juego."
            : "Guardado.";
        HiveShock.Logging.BridgeLog.Info(BridgeOptions.IsLocalHost(host)
            ? "Juego: este equipo (127.0.0.1)."
            : $"Juego: los efectos irán a {host}:{GamePort}.");
    }

    [RelayCommand]
    private void UseLocalGameHost()
    {
        GameHostText = "127.0.0.1";
        ApplyGameHost();
    }

    /// <summary>Intenta abrir la conexión con el juego (sin mandar nada) para saber si llega.</summary>
    [RelayCommand]
    private async Task TestGameHostAsync()
    {
        var host = Clean(GameHostText);
        if (!IsValidHost(host))
        {
            ApplyGameHost();
            return;
        }

        var port = GamePort;
        TestingGameHost = true;
        GameHostOk = false;
        GameHostWarn = false;
        GameHostStatus = $"Probando {host}:{port}…";
        try
        {
            using var client = new TcpClient();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            await client.ConnectAsync(host, port, cts.Token);
            GameHostOk = true;
            GameHostStatus = GameHostDirty
                ? $"El juego responde en {host}:{port}. Pulsa Guardar para usarlo."
                : $"El juego responde en {host}:{port}.";
        }
        catch (OperationCanceledException)
        {
            GameHostWarn = true;
            GameHostStatus = $"{host}:{port} no responde. ¿El juego está abierto con el mod? En ese PC, deja pasar el puerto {port} en el firewall.";
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionRefused)
        {
            GameHostWarn = true;
            GameHostStatus = $"{host} responde, pero nada escucha en el puerto {port}: abre el juego con el mod.";
        }
        catch (Exception ex)
        {
            GameHostWarn = true;
            GameHostStatus = $"No se pudo llegar a {host}:{port}: {ex.Message}";
        }
        finally
        {
            TestingGameHost = false;
        }
    }
}
