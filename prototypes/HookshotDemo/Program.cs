// Prototipo: receptor de HiveShock para Hookshot (OoT Switch 2 recompilado) SIN modificar Hookshot.
// Escucha el protocolo json-line de HiveShock (una línea {"action":"..."} por conexión) y escribe en la
// memoria de hookshot.exe con WriteProcessMemory, como un trainer.
//
// La ventana de memoria del juego empieza en un host fijo (A64_HOST_BASE = 0x100000000000) y la dirección del
// juego se suma a esa base. Una dirección menor que la base se toma como dirección del juego; una mayor, como
// dirección del proceso (la que muestra Cheat Engine).
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

const ulong GuestBase = 0x100000000000UL;

Options opt;
try { opt = Options.Parse(args); }
catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 1; }

if (opt.Help)
{
    Console.WriteLine(Options.HelpText);
    return 0;
}

var listener = new TcpListener(IPAddress.Loopback, opt.Port);
listener.Start();
Log($"Escuchando en 127.0.0.1:{opt.Port} (proceso '{opt.Process}')");

while (true)
{
    using var client = await listener.AcceptTcpClientAsync();
    try
    {
        client.ReceiveTimeout = 2000;
        using var reader = new StreamReader(client.GetStream(), Encoding.UTF8);
        var line = await reader.ReadLineAsync();
        if (string.IsNullOrWhiteSpace(line)) continue;
        Handle(line, opt);
    }
    catch (Exception ex)
    {
        Log("ERROR: " + ex.Message);
    }
}

static void Log(string m) => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {m}");

static void Handle(string line, Options opt)
{
    using var doc = JsonDocument.Parse(line);
    var root = doc.RootElement;
    var action = root.TryGetProperty("action", out var a) ? a.GetString() : null;
    Log($"<- {line.Trim()}");

    using var game = GameProcess.Open(opt.Process);
    if (game is null) { Log($"No encuentro '{opt.Process}.exe'. ¿Está el juego abierto?"); return; }

    switch (action)
    {
        case "ping":
            Log($"OK pid {game.Pid}; ventana de memoria {(game.IsMapped(GuestBase + 0x80000000UL) ? "presente" : "NO encontrada (¿otra base?)")}");
            break;

        case "peek":
        {
            var addr = Resolve(Addr(root, "addr"));
            var size = root.TryGetProperty("size", out var s) ? s.GetInt32() : 4;
            Log(game.Read(addr, size, out var v) ? $"0x{addr:X} = {v} (0x{v:X})" : $"No se pudo leer 0x{addr:X}");
            break;
        }

        case "poke":
        {
            var addr = Resolve(Addr(root, "addr"));
            var size = root.TryGetProperty("size", out var s) ? s.GetInt32() : 4;
            var value = root.GetProperty("value").GetInt64();
            Log(game.Write(addr, size, value) ? $"0x{addr:X} <- {value}" : $"No se pudo escribir 0x{addr:X}");
            break;
        }

        case "rupees":
        {
            if (opt.Rupees is null or { Length: 0 }) { Log("Falta --rupees <dirección>."); return; }
            var delta = root.TryGetProperty("value", out var d) ? d.GetInt64() : 0;
            // Se lee de la primera dirección y se escribe el resultado en todas (valor real + copias del HUD).
            var first = Resolve(opt.Rupees[0]);
            if (!game.Read(first, opt.RupeesSize, out var cur)) { Log($"No se pudo leer 0x{first:X}"); return; }
            var next = Math.Clamp(cur + delta, 0, opt.RupeesMax);
            var ok = 0;
            foreach (var r in opt.Rupees)
                if (game.Write(Resolve(r), opt.RupeesSize, next)) ok++;
            Log($"Rupias {cur} -> {next} ({ok}/{opt.Rupees.Length} direcciones)");
            break;
        }

        default:
            Log($"Acción sin implementar en el prototipo: {action}");
            break;
    }
}

static ulong Addr(JsonElement root, string name)
{
    var e = root.GetProperty(name);
    return e.ValueKind == JsonValueKind.Number ? e.GetUInt64() : Options.ParseAddr(e.GetString()!);
}

static ulong Resolve(ulong addr) => addr < GuestBase ? GuestBase + addr : addr;

sealed record Options(int Port, string Process, ulong[]? Rupees, int RupeesSize, long RupeesMax, bool Help)
{
    public const string HelpText = """
        HookshotDemo [--port 43000] [--process hookshot] [--rupees 0xA,0xB,...] [--rupees-size 2] [--rupees-max 999]
          --rupees       direcciones del contador de rupias separadas por comas (del juego o del proceso); lee de la primera y escribe en todas
          --rupees-size  bytes del contador: 1, 2 o 4 (por defecto 2)
          --rupees-max   tope al sumar (por defecto 999)
        Acciones por TCP (una línea JSON por conexión):
          {"action":"ping"}                           comprueba que encuentra hookshot.exe y la ventana de memoria
          {"action":"peek","addr":"0x...","size":4}   lee y muestra el valor
          {"action":"poke","addr":"0x...","size":4,"value":123}
          {"action":"rupees","value":10}              suma (o resta, si es negativo) al contador de rupias
        """;

    public static ulong ParseAddr(string s) =>
        s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? Convert.ToUInt64(s[2..], 16) : ulong.Parse(s);

    public static Options Parse(string[] a)
    {
        int port = 43000, size = 2;
        string proc = "hookshot";
        ulong[]? rupees = null;
        long max = 999;
        var help = false;
        for (var i = 0; i < a.Length; i++)
        {
            var name = a[i];
            string Next() => i + 1 < a.Length ? a[++i] : throw new ArgumentException($"Falta el valor de {name}");
            switch (name)
            {
                case "--port": port = int.Parse(Next()); break;
                case "--process": proc = Next().Replace(".exe", "", StringComparison.OrdinalIgnoreCase); break;
                case "--rupees": rupees = Next().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(ParseAddr).ToArray(); break;
                case "--rupees-size": size = int.Parse(Next()); break;
                case "--rupees-max": max = long.Parse(Next()); break;
                case "-h" or "--help": help = true; break;
                default: throw new ArgumentException($"Opción desconocida: {name}");
            }
        }
        if (size is not (1 or 2 or 4)) throw new ArgumentException("--rupees-size debe ser 1, 2 o 4");
        return new Options(port, proc, rupees, size, max, help);
    }
}

sealed class GameProcess : IDisposable
{
    private const uint Access = 0x0010 | 0x0020 | 0x0008 | 0x0400; // VM_READ | VM_WRITE | VM_OPERATION | QUERY_INFORMATION
    private readonly nint _h;
    public int Pid { get; }

    private GameProcess(nint h, int pid) { _h = h; Pid = pid; }

    public static GameProcess? Open(string name)
    {
        var p = System.Diagnostics.Process.GetProcessesByName(name).FirstOrDefault();
        if (p is null) return null;
        var h = OpenProcess(Access, false, p.Id);
        return h == 0
            ? throw new InvalidOperationException($"OpenProcess falló ({Marshal.GetLastWin32Error()}). ¿Hace falta ejecutar como administrador?")
            : new GameProcess(h, p.Id);
    }

    public bool IsMapped(ulong addr) =>
        VirtualQueryEx(_h, (nint)addr, out var mbi, (nint)Marshal.SizeOf<MBI>()) != 0 && mbi.State == 0x1000;

    public unsafe bool Read(ulong addr, int size, out long value)
    {
        long v = 0;
        var ok = ReadProcessMemory(_h, (nint)addr, &v, size, out var n) && n == size;
        value = size switch { 1 => (byte)v, 2 => (ushort)v, _ => (uint)v };
        return ok;
    }

    public unsafe bool Write(ulong addr, int size, long value) =>
        WriteProcessMemory(_h, (nint)addr, &value, size, out var n) && n == size;

    public void Dispose() => CloseHandle(_h);

    [StructLayout(LayoutKind.Sequential)]
    private struct MBI { public nint Base, AllocBase; public uint AllocProtect; public nint Region; public uint State, Protect, Type; }

    [DllImport("kernel32", SetLastError = true)] private static extern nint OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32")] private static extern bool CloseHandle(nint h);
    [DllImport("kernel32")] private static extern unsafe bool ReadProcessMemory(nint h, nint addr, void* buf, nint size, out nint read);
    [DllImport("kernel32")] private static extern unsafe bool WriteProcessMemory(nint h, nint addr, void* buf, nint size, out nint written);
    [DllImport("kernel32")] private static extern nint VirtualQueryEx(nint h, nint addr, out MBI mbi, nint len);
}
