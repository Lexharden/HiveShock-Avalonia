# 6. Mods para juegos de PC (y tu propio juego)

Esta guía explica cómo crear desde cero un mod que conecte HiveShock con un juego de PC. Empieza por identificar el
motor ([Elige tu camino](02-elige-tu-camino.md)) y ve a su sección:

- [Unity](#unity): BepInEx o MelonLoader, en C#.
- [Unreal Engine](#unreal-engine): UE4SS, en Lua (con el puente por archivo) o C++.
- [Emuladores](#emuladores): scripts Lua con direcciones de memoria.
- [Otros juegos y motores](#otros-juegos-y-motores): script extenders, Minecraft, GameMaker, RPG Maker…
- [Tu propio juego](#tu-propio-juego): Godot, Unity, JavaScript, C/C++.

> **Nunca** uses mods en juegos online competitivos ni en juegos con anti-trampas (Easy Anti-Cheat, BattlEye,
> Vanguard…). El streamer puede perder su cuenta. HiveShock es para juegos de un jugador.

## Cómo se crea un mod, en general

Todos los mods siguen el mismo ciclo:

1. **Instalar un cargador de mods** en el juego (BepInEx, UE4SS…). Es lo que hace que el juego cargue tu código.
2. **Crear el proyecto del mod** con la plantilla del cargador.
3. **Explorar el juego** para encontrar las clases, funciones y valores que quieres tocar (vida, jugador, enemigos).
4. **Escribir el mod**: arrancar el receptor de HiveShock, y en cada frame aplicar los efectos.
5. **Compilar, copiar al juego y probar** con el modo Pruebas de HiveShock.
6. **Crear el perfil** y publicarlo junto al mod.

---

## Unity

### ¿Mono o IL2CPP?

Mira la carpeta del juego:

- `<Juego>_Data/Managed/Assembly-CSharp.dll` existe → **Mono**. Es el caso fácil: el código del juego es C# que puedes
  leer casi tal cual.
- `GameAssembly.dll` y `<Juego>_Data/il2cpp_data/` → **IL2CPP**. El juego se convirtió a C++; se puede modear, pero
  con más pasos (ver [IL2CPP](#unity-il2cpp)).

### Paso 1: instala BepInEx 5 (Mono)

1. Descarga **BepInEx 5** desde [github.com/BepInEx/BepInEx/releases](https://github.com/BepInEx/BepInEx/releases):
   el `x64` para juegos de 64 bits (casi todos) o el `x86` para los de 32 bits.
2. Descomprímelo **en la carpeta del juego**, junto al `.exe`.
3. Abre el juego una vez y ciérralo. Se crean `BepInEx/plugins/`, `BepInEx/config/` y `BepInEx/LogOutput.log`.
4. (Recomendado) En `BepInEx/config/BepInEx.cfg`, sección `[Logging.Console]`, pon `Enabled = true` para ver una
   consola con los mensajes de los mods.
5. **Linux / Steam Deck (Proton):** en las opciones de lanzamiento de Steam pon
   `WINEDLLOVERRIDES="winhttp=n,b" %command%`.

En `LogOutput.log` verás una línea `Running under Unity v20XX.X.XX`: apunta la versión, la necesitarás.

### Paso 2: explora el juego

- **Leer el código:** abre `<Juego>_Data/Managed/Assembly-CSharp.dll` con [dnSpyEx](https://github.com/dnSpyEx/dnSpy) o
  [ILSpy](https://github.com/icsharpcode/ILSpy). Busca (Ctrl+Shift+K en dnSpyEx) palabras como `Health`, `Player`,
  `Damage`, `Die`, `Spawn`, `Enemy`, `Pause`.
- **Ver el juego en marcha:** instala el mod [UnityExplorer](https://github.com/yukieiji/UnityExplorer) (en
  `BepInEx/plugins`). Abre una ventana dentro del juego donde ves los objetos de la escena, sus componentes y sus
  valores, y puedes cambiarlos en vivo. Es la forma más rápida de descubrir que, por ejemplo, la vida está en
  `PlayerHealth.currentHealth`.

Apunta: la **clase del jugador**, el **campo o método de la vida**, **cómo se sabe si el juego está en pausa o en un
menú**, y **qué método se llama al morir**.

### Paso 3: crea el proyecto

Instala el [SDK de .NET](https://dotnet.microsoft.com/download) y, en una terminal:

```bash
dotnet new install BepInEx.Templates --nuget-source https://nuget.bepinex.dev/v3/index.json
dotnet new bepinex5plugin -n HiveShockMiJuego -T netstandard2.0 -U 2021.3.0
```

Cambia `2021.3.0` por la versión de Unity que apuntaste (`-T net35` para juegos de Unity muy viejos, anteriores a
2017). Después:

1. Copia [`examples/csharp/HiveShockListener.cs`](../examples/csharp/HiveShockListener.cs) a la carpeta del proyecto.
2. Para usar las clases del juego, añade una referencia a su código en `HiveShockMiJuego.csproj`:

```xml
<ItemGroup>
  <Reference Include="Assembly-CSharp">
    <HintPath>C:\Program Files (x86)\Steam\steamapps\common\MiJuego\MiJuego_Data\Managed\Assembly-CSharp.dll</HintPath>
    <Private>false</Private>
  </Reference>
</ItemGroup>
```

### Paso 4: escribe el mod

Sustituye el contenido de `Plugin.cs`. Los nombres `PlayerHealth`, `currentHealth`, `maxHealth`, `Die` y `GameManager.IsPaused`
son de ejemplo: cámbialos por los que encontraste en el paso 2.

```csharp
using BepInEx;
using HarmonyLib;
using HiveShockSdk;
using UnityEngine;

namespace HiveShockMiJuego
{
    [BepInPlugin("tunombre.hiveshock.mijuego", "HiveShock para Mi Juego", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        internal static HiveShockListener Hive;

        private void Awake()
        {
            Hive = new HiveShockListener();                 // 127.0.0.1:43000
            Hive.Log += message => Logger.LogInfo(message);
            try
            {
                Hive.Start();
            }
            catch (System.Net.Sockets.SocketException)
            {
                Logger.LogError("No se pudo abrir el puerto 43000. ¿Hay otro juego con HiveShock abierto?");
                Hive = null;
            }

            Harmony.CreateAndPatchAll(typeof(Patches));     // los avisos de muerte (abajo)
        }

        // Unity llama a Update() una vez por frame, en el hilo del juego: aquí se aplican los efectos.
        private void Update()
        {
            if (Hive == null || !PlayerCanReceiveEffects()) return;

            HiveShockEffect fx;
            for (var i = 0; i < 4 && Hive.TryDequeue(out fx); i++)   // como mucho 4 por frame
            {
                Apply(fx);
            }
        }

        private static bool PlayerCanReceiveEffects()
        {
            var player = Object.FindObjectOfType<PlayerHealth>();   // EJEMPLO: la clase del jugador
            return player != null && !GameManager.IsPaused;         // EJEMPLO: cómo sabe el juego que está en pausa
        }

        private void Apply(HiveShockEffect fx)
        {
            var player = Object.FindObjectOfType<PlayerHealth>();
            var who = string.IsNullOrEmpty(fx.User) ? "Alguien" : fx.User;

            switch (fx.Action)
            {
                case "heal":
                    var amount = Mathf.Clamp((float)fx.GetNumber("value", 10), 1, 100);
                    player.currentHealth = Mathf.Min(player.currentHealth + amount, player.maxHealth);
                    Logger.LogInfo(who + " te cura " + amount);
                    break;
                case "damage":
                    var hit = Mathf.Clamp((float)fx.GetNumber("value", 10), 1, 100);
                    player.currentHealth = Mathf.Max(player.currentHealth - hit, 1);   // no mata
                    break;
                case "clear_queue":
                    Hive.Clear();
                    break;
                default:
                    Hive.SendEvent("effect_rejected", "action", fx.Action);
                    break;
            }
        }

        private void OnDestroy()
        {
            if (Hive != null) Hive.Dispose();
        }
    }

    // Harmony ejecuta estos métodos cuando el juego llama a los suyos.
    internal static class Patches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(PlayerHealth), "Die")]   // EJEMPLO: el método de muerte del juego
        private static void AfterDie()
        {
            if (Plugin.Hive != null) Plugin.Hive.SendEvent("player_death");
        }
    }
}
```

Notas:

- **`FindObjectOfType` es lento** si se llama mucho. Para un mod serio, guarda el jugador en una variable y búscalo
  solo cuando sea `null` (al cambiar de escena).
- **Mensajes en pantalla:** lo más sencillo es dibujarlos con `OnGUI()` (`GUI.Label`) durante unos segundos.
- **Harmony** puede ejecutar código antes (`HarmonyPrefix`) o después (`HarmonyPostfix`) de cualquier método del juego, y
  leer o cambiar sus argumentos. Es la herramienta para detectar muertes, impedir daño (invencible) o multiplicar
  la velocidad. Documentación: [harmony.pardeike.net](https://harmony.pardeike.net/).

### Paso 5: compila y prueba

```bash
dotnet build -c Release
```

Copia `bin/Release/netstandard2.0/HiveShockMiJuego.dll` a `BepInEx/plugins/`. Abre el juego: en la consola de BepInEx
debe salir `[HiveShock] Escuchando efectos en 127.0.0.1:43000`. Después, con HiveShock en modo Pruebas, lanza efectos
([guía de pruebas](09-probar-y-solucionar.md)).

### MelonLoader (alternativa a BepInEx)

Si el juego ya tiene una comunidad en MelonLoader, úsalo: instálalo con su instalador
([github.com/LavaGang/MelonLoader](https://github.com/LavaGang/MelonLoader)), crea una librería de clases y referencia
`MelonLoader.dll` (de la carpeta `MelonLoader/` del juego). La estructura es la misma, con otros nombres:

```csharp
using MelonLoader;
using HiveShockSdk;

[assembly: MelonInfo(typeof(HiveShockMiJuego.HiveShockMod), "HiveShock para Mi Juego", "1.0.0", "TuNombre")]
[assembly: MelonGame("Estudio", "Mi Juego")]   // los nombres exactos salen en el log de MelonLoader

namespace HiveShockMiJuego
{
    public class HiveShockMod : MelonMod
    {
        private HiveShockListener _hive;

        public override void OnInitializeMelon()
        {
            _hive = new HiveShockListener();
            _hive.Log += message => LoggerInstance.Msg(message);
            _hive.Start();
        }

        public override void OnUpdate()   // cada frame, en el hilo del juego
        {
            HiveShockEffect fx;
            while (_hive.TryDequeue(out fx)) { /* aplicar, como en BepInEx */ }
        }

        public override void OnDeinitializeMelon() => _hive.Dispose();
    }
}
```

El `.dll` compilado va en la carpeta `Mods/` del juego. MelonLoader incluye Harmony (`HarmonyLib`) igual que BepInEx.

### Unity IL2CPP

En IL2CPP no hay `Assembly-CSharp.dll` con código: hay que generar «envoltorios» de las clases del juego.

- Usa **BepInEx 6** (versión *bleeding edge* para IL2CPP) o **MelonLoader**: los dos generan los envoltorios solos al
  primer arranque (carpeta `interop/` o `Il2CppAssemblies/`). Referencia esos `.dll` en tu proyecto.
- `HiveShockListener.cs` funciona igual: tu mod corre en un .NET normal, con hilos y sockets.
- Lo que cambia es tocar el juego: algunos tipos y listas usan versiones especiales (`Il2CppSystem...`), y para
  registrar componentes propios hace falta registrarlos en IL2CPP. Sigue la documentación del cargador y busca mods
  de ese juego como ejemplo.
- Para explorar: **UnityExplorer** tiene versión IL2CPP; para leer el código, **Il2CppDumper** o **Cpp2IL**.

---

## Unreal Engine

Para Unreal se usa [UE4SS](https://github.com/UE4SS-RE/RE-UE4SS) (Unreal Engine 4/5 Scripting System). Permite mods en
**Lua** (más fácil) o en **C++** (más potente).

### Paso 1: instala UE4SS

1. Busca la carpeta del ejecutable real del juego: `<Juego>/<NombreDelProyecto>/Binaries/Win64/` (donde está
   `<Proyecto>-Win64-Shipping.exe`).
2. Descomprime ahí la última versión de UE4SS.
3. Abre el juego. Si funciona, se crea `UE4SS.log` junto al ejecutable. En `UE4SS-settings.ini` puedes activar la
   consola (`GuiConsoleEnabled = 1`), que incluye **Live View**: un explorador de los objetos del juego en vivo.

### Paso 2: explora

Con **Live View** busca el personaje del jugador (suele llamarse `..._Character_C`, `BP_Player_C` o similar) y mira sus
propiedades (`Health`, `CurrentHP`…). UE4SS también puede volcar los headers del juego (*dumpers* en la consola) para
ver todas las clases y funciones.

### Paso 3, opción Lua: mod + puente por archivo

El Lua de UE4SS no trae sockets, así que se usa el **puente por archivo** del SDK: `hiveshock.py relay` recibe los
efectos de HiveShock y los escribe en un archivo, y el mod lee ese archivo.

1. Crea la carpeta del mod: `Mods/HiveShock/Scripts/` (en versiones recientes de UE4SS, `ue4ss/Mods/HiveShock/Scripts/`).
2. Copia [`examples/lua/hiveshock_file.lua`](../examples/lua/hiveshock_file.lua) a esa carpeta `Scripts/`.
3. Crea `Scripts/main.lua`:

```lua
local HiveShock = require("hiveshock_file")
-- Las mismas rutas que le darás al puente (barras normales también en Windows).
local hive = HiveShock.new("C:/HiveShock/hiveshock_efectos.jsonl", "C:/HiveShock/hiveshock_eventos.jsonl")
local queue = {}

local function player()
    local p = FindFirstOf("BP_Player_C")            -- EJEMPLO: la clase del jugador (Live View)
    if p and p:IsValid() then return p end
    return nil
end

local function apply(p, fx)
    if fx.action == "heal" then
        p.Health = math.min(p.Health + (fx.value or 10), p.MaxHealth)   -- EJEMPLO: sus propiedades
    elseif fx.action == "damage" then
        p.Health = math.max(p.Health - (fx.value or 10), 1)
    else
        hive:send_event("effect_rejected", { action = fx.action })
    end
end

-- Cada 100 ms: leer efectos nuevos y aplicarlos en el hilo del juego.
LoopAsync(100, function()
    for _, fx in ipairs(hive:poll()) do queue[#queue + 1] = fx end
    if #queue > 0 then
        ExecuteInGameThread(function()
            local p = player()
            if not p then return end                -- sin jugador (menú, carga): esperan en la cola
            local fx = table.remove(queue, 1)
            apply(p, fx)
        end)
    end
    return false                                    -- false = seguir repitiendo
end)
```

4. Activa el mod: añade la línea `HiveShock : 1` a `Mods/mods.txt` (o crea un archivo vacío `enabled.txt` dentro de
   `Mods/HiveShock/`).
5. Antes de jugar, abre el puente (déjalo abierto):

```bash
python3 tools/hiveshock.py relay --out C:/HiveShock/hiveshock_efectos.jsonl --events C:/HiveShock/hiveshock_eventos.jsonl
```

Para detectar la muerte, usa `RegisterHook` sobre la función de muerte del personaje (la encuentras con Live View o en
los headers volcados) y llama a `hive:send_event("player_death")`.

### Paso 3, opción C++

Para no depender del puente, crea un mod de C++ de UE4SS con su plantilla oficial (requiere compilar contra la misma
versión de UE4SS), incluye [`hiveshock.hpp`](../examples/cpp/hiveshock.hpp) y aplica los efectos en la función de
actualización del mod. Es más trabajo de configuración, pero el resultado es un solo archivo para el usuario.

---

## Emuladores

Muchos emuladores (BizHawk, por ejemplo) ejecutan scripts Lua que pueden **leer y escribir la RAM** de la consola en
cada frame. Es como un [recomp sin decomp](05-recomp.md#paso-1-investiga-antes-de-programar): hay que encontrar las
direcciones de la vida, los enemigos y el estado del juego.

Como el Lua de los emuladores normalmente no abre sockets, se usa el **puente por archivo**:

```lua
-- Script de BizHawk (ejemplo para N64; las funciones de memoria dependen del emulador)
local HiveShock = dofile("C:/HiveShock/sdk/examples/lua/hiveshock_file.lua")
local hive = HiveShock.new("C:/HiveShock/hiveshock_efectos.jsonl", "C:/HiveShock/hiveshock_eventos.jsonl")

memory.usememorydomain("RDRAM")
local HP = 0x11A600                         -- EJEMPLO: dirección encontrada buscando tu vida en la RAM

while true do
    for _, fx in ipairs(hive:poll()) do
        if fx.action == "heal" then
            memory.write_u16_be(HP, memory.read_u16_be(HP) + (fx.value or 16))
            gui.addmessage((fx.user or "Alguien") .. " te cura")
        end
    end
    emu.frameadvance()
end
```

Y el puente abierto mientras juegas: `python3 tools/hiveshock.py relay --out ... --events ...`. Consulta la
documentación de Lua de tu emulador para los nombres exactos de las funciones de memoria y los dominios.

---

## Otros juegos y motores

| Juego o motor | Cómo |
| --- | --- |
| **Skyrim, Fallout** (SKSE, F4SE) | Plugin de C++ con la plantilla del script extender (CommonLibSSE…) + `hiveshock.hpp`. Aplica los efectos en una tarea del hilo principal del juego. |
| **Minecraft Java** (Fabric, Forge) | Mod en Java: un `ServerSocket` en un hilo que mete las líneas en una cola concurrente, y en el evento de *tick* del cliente/servidor se aplican. El protocolo es el mismo: líneas JSON (Gson ya viene con Minecraft). |
| **Juegos de Source** (Garry's Mod…) | Addon en Lua si el juego tiene módulos de sockets, o el puente por archivo. |
| **GameMaker** | `network_create_server_raw(network_socket_tcp, 43000, 4)` y el evento *Async – Networking* para leer los datos; `json_parse` para cada línea. |
| **RPG Maker MV/MZ** | Plugin en JavaScript: el juego corre en NW.js, que tiene el módulo `net` de Node (ver el ejemplo de JavaScript abajo). |
| **Cualquier juego con Lua y lectura de archivos** | El puente por archivo y [`hiveshock_file.lua`](../examples/lua/hiveshock_file.lua). |
| **Un juego sin ningún sistema de mods** | HiveShock puede mandar **teclas** al juego (macros de teclas en la app), sin ningún mod. Es limitado, pero no requiere programar. |

---

## Tu propio juego

Si el juego es tuyo, es el caso más fácil: añade el receptor y llama a tus propias funciones.

### Unity (tu juego)

Copia `HiveShockListener.cs` al proyecto y crea un componente:

```csharp
using HiveShockSdk;
using UnityEngine;

public class HiveShockReceiver : MonoBehaviour
{
    private HiveShockListener _hive;
    public PlayerHealth player;   // tu script de vida

    private void Awake() { _hive = new HiveShockListener(); _hive.Start(); DontDestroyOnLoad(gameObject); }

    private void Update()
    {
        HiveShockEffect fx;
        while (_hive.TryDequeue(out fx))
        {
            if (fx.Action == "heal") player.Heal((int)fx.GetNumber("value", 1));
        }
    }

    private void OnDestroy() { _hive.Dispose(); }
}
```

### Godot 4 (GDScript)

Añade este script como *autoload* (Proyecto → Configuración → Autoload):

```gdscript
extends Node

signal effect_received(effect: Dictionary)

var _server := TCPServer.new()
var _clients: Array[StreamPeerTCP] = []
var _buffers := {}

func _ready() -> void:
	var err := _server.listen(43000, "127.0.0.1")
	if err != OK:
		push_warning("HiveShock: no se pudo abrir el puerto 43000")

func _process(_delta: float) -> void:
	while _server.is_connection_available():
		var client := _server.take_connection()
		_clients.append(client)
		_buffers[client] = ""
	for client in _clients.duplicate():
		client.poll()
		var available := client.get_available_bytes()
		if available > 0:
			_buffers[client] += client.get_utf8_string(available)
		var text: String = _buffers[client]
		while text.find("\n") != -1:
			var line := text.substr(0, text.find("\n"))
			text = text.substr(text.find("\n") + 1)
			var data = JSON.parse_string(line)
			if data is Dictionary:
				effect_received.emit(data)
		_buffers[client] = text
		if client.get_status() != StreamPeerTCP.STATUS_CONNECTED:
			_clients.erase(client)
			_buffers.erase(client)
```

Y en tu jugador: `HiveShock.effect_received.connect(func(fx): if fx.get("action") == "heal": heal(int(fx.get("value", 1))))`.
Como `_process` corre en el hilo del juego, puedes aplicar los efectos directamente (o guardarlos en una cola si el
jugador está en un menú).

### JavaScript (Node.js, Electron, NW.js, RPG Maker MV/MZ)

```js
const net = require("net");

const queue = [];
const server = net.createServer((socket) => {
  let buffer = "";
  socket.setEncoding("utf8");
  socket.on("data", (chunk) => {
    buffer += chunk;
    let nl;
    while ((nl = buffer.indexOf("\n")) >= 0) {
      const line = buffer.slice(0, nl).trim();
      buffer = buffer.slice(nl + 1);
      if (!line) continue;
      try { queue.push(JSON.parse(line)); } catch { /* línea inválida */ }
    }
  });
  socket.on("error", () => {});
});
server.listen(43000, "127.0.0.1");

function sendEvent(event, fields = {}) {
  const client = net.createConnection(43002, "127.0.0.1", () => {
    client.end(JSON.stringify({ event, ...fields }) + "\n");
  });
  client.on("error", () => {});   // HiveShock cerrado: se ignora
}

// En el bucle del juego:
// while (queue.length) { const fx = queue.shift(); if (fx.action === "heal") heal(fx.value ?? 1); }
```

### C o C++ (tu motor)

Usa [`hiveshock.hpp`](../examples/cpp/hiveshock.hpp) como en el [port con decomp](04-port-decomp.md#paso-3-escribe-el-puente).

---

## Después

- Crea el perfil: [PROFILES.md](../PROFILES.md).
- Diseña bien los efectos: [Diseñar efectos](07-disenar-efectos.md).
- Prueba: [Probar y solucionar problemas](09-probar-y-solucionar.md).
- Publica: [Publicar](10-publicar.md).
