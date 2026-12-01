using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace HiveShock.Overlays;

/// <summary>
/// Dominio propio para las direcciones de los overlays (p. ej. un registro DNS que apunta a 127.0.0.1), para no
/// pegar IPs en OBS. Limpia lo que pegue el usuario y comprueba a dónde apunta.
/// </summary>
public static partial class OverlayHost
{
    /// <summary>
    /// Deja solo el nombre de host en minúsculas: quita <c>http(s)://</c>, ruta, consulta, puerto y el punto final.
    /// Devuelve "" si no es un nombre de dominio válido (las IP no cuentan como dominio; <c>localhost</c> sí).
    /// </summary>
    public static string Normalize(string? value)
    {
        var v = (value ?? "").Trim();
        var scheme = v.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
        {
            v = v[(scheme + 3)..];
        }

        var cut = v.IndexOfAny(['/', '?', '#']);
        if (cut >= 0)
        {
            v = v[..cut];
        }

        var at = v.LastIndexOf('@');
        if (at >= 0)
        {
            v = v[(at + 1)..];
        }

        var colon = v.IndexOf(':');
        if (colon >= 0)
        {
            v = v[..colon];
        }

        v = v.TrimEnd('.').ToLowerInvariant();
        if (v == "localhost")
        {
            return v;
        }

        return v.Length <= 253 && HostRegex().IsMatch(v) && !IPAddress.TryParse(v, out _) ? v : "";
    }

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

    // Etiquetas de 1–63 letras, números o guiones (sin guion al principio ni al final), al menos dos.
    [GeneratedRegex(@"^(?=.{1,253}$)([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$")]
    private static partial Regex HostRegex();
}
