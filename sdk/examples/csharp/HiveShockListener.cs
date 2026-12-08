// HiveShock SDK — receptor de efectos para mods en C# (BepInEx, MelonLoader, Unity, XNA/FNA, .NET).
// Un solo archivo, sin dependencias. Compatible con .NET Framework 4.x, .NET Standard 2.0 y C# 7.3.
// Protocolo: https://github.com/Lexharden/HiveShock/blob/main/sdk/PROTOCOL.md
// Licencia: MIT. Cópialo en tu mod y cámbialo como quieras.
//
// Uso:
//   var hive = new HiveShockListener();      // puerto 43000, solo este equipo
//   hive.Start();
//   // En el Update() del juego (hilo principal), cuando el jugador pueda recibir efectos:
//   HiveShockEffect fx;
//   while (hive.TryDequeue(out fx)) {
//       switch (fx.Action) {
//           case "heal": Player.Heal((int)fx.GetNumber("value", 1)); break;
//           default: hive.SendEvent("effect_rejected", "action", fx.Action); break;
//       }
//       Hud.Toast(fx.User + ": " + fx.Action);
//   }
//   // Al morir el jugador:
//   hive.SendEvent("player_death");
//   // Al cerrar el juego:
//   hive.Dispose();

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace HiveShockSdk
{
    /// <summary>Un efecto recibido de HiveShock.</summary>
    public sealed class HiveShockEffect
    {
        internal HiveShockEffect(string raw, Dictionary<string, object> fields)
        {
            Raw = raw;
            Fields = fields;
            ReceivedUtc = DateTime.UtcNow;
        }

        /// <summary>La línea JSON tal cual llegó.</summary>
        public string Raw { get; private set; }

        /// <summary>Campos del mensaje: string, double, bool, null, o el JSON en texto si es un objeto o una lista.</summary>
        public IDictionary<string, object> Fields { get; private set; }

        public DateTime ReceivedUtc { get; private set; }

        /// <summary>Qué hacer («heal», «spawn»…). Vacío si el mensaje no lo trae.</summary>
        public string Action { get { return GetString("action", ""); } }

        /// <summary>Nombre del espectador. Vacío en pruebas sin espectador.</summary>
        public string User { get { return GetString("user", ""); } }

        public string GetString(string key, string fallback)
        {
            object value;
            if (!Fields.TryGetValue(key, out value) || value == null) return fallback;
            if (value is string) return (string)value;
            if (value is double) return ((double)value).ToString(CultureInfo.InvariantCulture);
            if (value is bool) return (bool)value ? "true" : "false";
            return value.ToString();
        }

        public double GetNumber(string key, double fallback)
        {
            object value;
            if (!Fields.TryGetValue(key, out value) || value == null) return fallback;
            if (value is double) return (double)value;
            if (value is bool) return (bool)value ? 1 : 0;
            double parsed;
            return value is string && double.TryParse((string)value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                ? parsed
                : fallback;
        }

        public bool GetBool(string key, bool fallback)
        {
            object value;
            if (!Fields.TryGetValue(key, out value) || value == null) return fallback;
            if (value is bool) return (bool)value;
            if (value is double) return (double)value != 0;
            return value is string ? string.Equals((string)value, "true", StringComparison.OrdinalIgnoreCase) : fallback;
        }
    }

    /// <summary>
    /// Escucha los efectos de HiveShock en un hilo propio y los deja en una cola para el hilo del juego.
    /// También manda eventos (player_death…) a HiveShock sin bloquear nunca al juego.
    /// </summary>
    public sealed class HiveShockListener : IDisposable
    {
        public const int DefaultGamePort = 43000;
        public const int DefaultEventPort = 43002;

        /// <summary>Máximo de efectos esperando en la cola: lo que llegue después se descarta.</summary>
        public int MaxPending = 1000;

        /// <summary>Un evento que no se pudo entregar en este tiempo (HiveShock cerrado) se descarta.</summary>
        public TimeSpan EventMaxAge = TimeSpan.FromSeconds(15);

        /// <summary>Mensajes de diagnóstico (conexiones, errores). Se llama desde hilos de fondo.</summary>
        public event Action<string> Log;

        private readonly int _port;
        private readonly bool _allowLan;
        private readonly int _eventPort;
        private readonly ConcurrentQueue<HiveShockEffect> _effects = new ConcurrentQueue<HiveShockEffect>();
        private readonly BlockingCollection<KeyValuePair<DateTime, string>> _events =
            new BlockingCollection<KeyValuePair<DateTime, string>>(256);
        private TcpListener _listener;
        private Thread _acceptThread;
        private Thread _eventThread;
        private volatile bool _running;

        /// <param name="port">Puerto de efectos (gamePort del perfil).</param>
        /// <param name="allowLan">true = aceptar efectos de otros equipos de la red. Déjalo en false salvo que el jugador lo active.</param>
        /// <param name="eventPort">Puerto de eventos de HiveShock (eventPort del perfil).</param>
        public HiveShockListener(int port = DefaultGamePort, bool allowLan = false, int eventPort = DefaultEventPort)
        {
            _port = port;
            _allowLan = allowLan;
            _eventPort = eventPort;
        }

        public bool IsRunning { get { return _running; } }

        /// <summary>Efectos esperando a que el juego los aplique.</summary>
        public int Pending { get { return _effects.Count; } }

        /// <summary>Abre el puerto. Lanza SocketException si está ocupado (¿otro juego con HiveShock abierto?).</summary>
        public void Start()
        {
            if (_running) return;
            _listener = new TcpListener(_allowLan ? IPAddress.Any : IPAddress.Loopback, _port);
            _listener.Start();
            _running = true;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "HiveShock effects" };
            _acceptThread.Start();
            _eventThread = new Thread(EventLoop) { IsBackground = true, Name = "HiveShock events" };
            _eventThread.Start();
            Info("Escuchando efectos en " + (_allowLan ? "0.0.0.0" : "127.0.0.1") + ":" + _port);
        }

        /// <summary>Saca el siguiente efecto. Llámalo desde el hilo del juego.</summary>
        public bool TryDequeue(out HiveShockEffect effect)
        {
            return _effects.TryDequeue(out effect);
        }

        /// <summary>Mira el siguiente efecto sin sacarlo (p. ej. para esperar a que haya sitio para un enemigo).</summary>
        public bool TryPeek(out HiveShockEffect effect)
        {
            return _effects.TryPeek(out effect);
        }

        /// <summary>Vacía la cola (acción «clear_queue»).</summary>
        public int Clear()
        {
            var removed = 0;
            HiveShockEffect ignored;
            while (_effects.TryDequeue(out ignored)) removed++;
            return removed;
        }

        /// <summary>Manda un evento a HiveShock. No bloquea: si HiveShock no está abierto, se descarta al rato.</summary>
        /// <param name="name">p. ej. «player_death».</param>
        /// <param name="keyValues">Campos extra en pares: "action", "spawn", "pending", 3…</param>
        public void SendEvent(string name, params object[] keyValues)
        {
            var sb = new StringBuilder("{\"event\":");
            Json.WriteString(sb, name);
            for (var i = 0; i + 1 < keyValues.Length; i += 2)
            {
                sb.Append(',');
                Json.WriteString(sb, Convert.ToString(keyValues[i], CultureInfo.InvariantCulture));
                sb.Append(':');
                Json.WriteValue(sb, keyValues[i + 1]);
            }

            sb.Append("}\n");
            if (!_events.TryAdd(new KeyValuePair<DateTime, string>(DateTime.UtcNow, sb.ToString())))
            {
                Info("Cola de eventos llena: evento descartado");
            }
        }

        public void Stop()
        {
            if (!_running) return;
            _running = false;
            try { _listener.Stop(); } catch (Exception) { }
            _events.CompleteAdding();
        }

        public void Dispose()
        {
            Stop();
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client;
                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch (Exception)
                {
                    if (_running) Thread.Sleep(100);
                    continue;
                }

                // HiveShock manda los efectos de uno en uno: atender cada conexión aquí mismo basta.
                try
                {
                    using (client)
                    {
                        client.ReceiveTimeout = 2000;
                        ReadLines(client.GetStream());
                    }
                }
                catch (Exception ex)
                {
                    Info("Error al leer un efecto: " + ex.Message);
                }
            }
        }

        private void ReadLines(Stream stream)
        {
            var buffer = new byte[4096];
            var data = new MemoryStream();
            while (data.Length < 64 * 1024)
            {
                int read;
                try
                {
                    read = stream.Read(buffer, 0, buffer.Length);
                }
                catch (IOException)
                {
                    break; // timeout o corte: procesa lo que haya llegado
                }

                if (read <= 0) break;
                data.Write(buffer, 0, read);
                if (Array.IndexOf(buffer, (byte)'\n', 0, read) >= 0) break;
            }

            var text = Encoding.UTF8.GetString(data.ToArray());
            foreach (var line in text.Split('\n'))
            {
                var trimmed = line.Trim();
                if (trimmed.Length == 0) continue;
                Dictionary<string, object> fields;
                if (!Json.TryParseObject(trimmed, out fields))
                {
                    Info("Mensaje que no es JSON: " + trimmed);
                    continue;
                }

                if (_effects.Count >= MaxPending)
                {
                    Info("Cola llena: efecto descartado: " + trimmed);
                    continue;
                }

                _effects.Enqueue(new HiveShockEffect(trimmed, fields));
            }
        }

        private void EventLoop()
        {
            TcpClient client = null;
            try
            {
                foreach (var item in _events.GetConsumingEnumerable())
                {
                    var bytes = Encoding.UTF8.GetBytes(item.Value);
                    while (_running)
                    {
                        if (DateTime.UtcNow - item.Key > EventMaxAge)
                        {
                            break; // HiveShock no está: este evento ya no importa
                        }

                        try
                        {
                            if (client == null)
                            {
                                client = new TcpClient();
                                client.Connect(IPAddress.Loopback, _eventPort);
                            }

                            client.GetStream().Write(bytes, 0, bytes.Length);
                            break;
                        }
                        catch (Exception)
                        {
                            if (client != null) client.Close();
                            client = null;
                            Thread.Sleep(1000);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Info("Hilo de eventos: " + ex.Message);
            }
            finally
            {
                if (client != null) client.Close();
            }
        }

        private void Info(string message)
        {
            var log = Log;
            if (log != null) log("[HiveShock] " + message);
        }
    }

    /// <summary>JSON mínimo: un objeto de un nivel (lo que manda HiveShock). Objetos y listas anidados quedan en texto.</summary>
    internal static class Json
    {
        public static bool TryParseObject(string text, out Dictionary<string, object> result)
        {
            result = new Dictionary<string, object>(StringComparer.Ordinal);
            var i = 0;
            try
            {
                SkipWs(text, ref i);
                if (i >= text.Length || text[i] != '{') return false;
                i++;
                SkipWs(text, ref i);
                if (i < text.Length && text[i] == '}') return true;
                while (i < text.Length)
                {
                    SkipWs(text, ref i);
                    var key = ReadString(text, ref i);
                    SkipWs(text, ref i);
                    if (text[i] != ':') return false;
                    i++;
                    SkipWs(text, ref i);
                    result[key] = ReadValue(text, ref i);
                    SkipWs(text, ref i);
                    if (text[i] == ',') { i++; continue; }
                    if (text[i] == '}') return true;
                    return false;
                }
            }
            catch (Exception)
            {
                // índice fuera de rango o formato roto
            }

            return false;
        }

        private static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static object ReadValue(string s, ref int i)
        {
            var c = s[i];
            if (c == '"') return ReadString(s, ref i);
            if (c == '{' || c == '[') return ReadNested(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            var start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string ReadString(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException();
            i++;
            var sb = new StringBuilder();
            while (s[i] != '"')
            {
                var c = s[i++];
                if (c != '\\') { sb.Append(c); continue; }
                var e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        // Los pares sustitutos (emoji) se unen solos: un string de C# es UTF-16.
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: sb.Append(e); break; // \" \\ \/
                }
            }

            i++;
            return sb.ToString();
        }

        private static string ReadNested(string s, ref int i)
        {
            var start = i;
            var depth = 0;
            var inString = false;
            for (; i < s.Length; i++)
            {
                var c = s[i];
                if (inString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') inString = false;
                    continue;
                }

                if (c == '"') inString = true;
                else if (c == '{' || c == '[') depth++;
                else if ((c == '}' || c == ']') && --depth == 0) { i++; break; }
            }

            return s.Substring(start, i - start);
        }

        public static void WriteString(StringBuilder sb, string value)
        {
            sb.Append('"');
            foreach (var c in value ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }

            sb.Append('"');
        }

        public static void WriteValue(StringBuilder sb, object value)
        {
            if (value == null) sb.Append("null");
            else if (value is bool) sb.Append((bool)value ? "true" : "false");
            else if (value is string) WriteString(sb, (string)value);
            else if (value is IFormattable) sb.Append(((IFormattable)value).ToString(null, CultureInfo.InvariantCulture));
            else WriteString(sb, value.ToString());
        }
    }
}
