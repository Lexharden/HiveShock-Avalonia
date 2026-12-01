using System.Net;
using System.Net.Sockets;

namespace HiveShock.Overlays;

/// <summary>
/// Dominio de HiveShock para las direcciones de los overlays: <see cref="Domain"/> apunta a 127.0.0.1 (solo DNS),
/// así cada equipo llega a su propio servidor local y en OBS no hace falta pegar IPs. Es el mismo para todos.
/// </summary>
public static class OverlayHost
{
    /// <summary>El dominio de los overlays (registro A a 127.0.0.1, sin proxy de Cloudflare).</summary>
    public const string Domain = "hiveshock.yafel.dev";

    /// <summary>Resultado de comprobar a dónde apunta un dominio.</summary>
    public enum Check
    {
        /// <summary>Apunta a este equipo (127.0.0.1, ::1 o una IP de sus tarjetas de red).</summary>
        ThisMachine,

        /// <summary>Resuelve, pero a otra máquina (p. ej. la nube de Cloudflare sigue activada).</summary>
        Elsewhere,

        /// <summary>No resuelve (aún no se propagó, está mal escrito o el router bloquea respuestas a 127.0.0.1).</summary>
        NotFound,
    }

    /// <summary>Resuelve el dominio y dice si apunta a este equipo; <paramref name="addresses"/> lleva lo que respondió.</summary>
    public static async Task<(Check Result, IReadOnlyList<IPAddress> Addresses)> CheckAsync(string host, CancellationToken ct = default)
    {
        IPAddress[] found;
        try
        {
            found = await Dns.GetHostAddressesAsync(host, ct).ConfigureAwait(false);
        }
        catch (SocketException)
        {
            return (Check.NotFound, []);
        }

        if (found.Length == 0)
        {
            return (Check.NotFound, []);
        }

        return (found.Any(IsThisMachine) ? Check.ThisMachine : Check.Elsewhere, found);
    }

    /// <summary>¿Es una dirección de este equipo (loopback o de una de sus interfaces)?</summary>
    public static bool IsThisMachine(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        try
        {
            return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Any(u => u.Address.Equals(address));
        }
        catch (Exception)
        {
            return false;
        }
    }
}
