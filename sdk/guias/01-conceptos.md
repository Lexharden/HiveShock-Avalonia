# 1. Conceptos básicos

Esta guía es para quien **nunca ha programado** o nunca ha tocado un mod. Explica las palabras que salen en el resto
de la documentación. Si ya sabes qué es un socket TCP y un hilo, sáltala y ve a [Elige tu camino](02-elige-tu-camino.md).

## Cómo funciona HiveShock, en una imagen

```
  Espectador               HiveShock (la app)                      Tu juego
  ──────────               ──────────────────                      ────────
  manda una rosa  ──►  «la rosa cura 3 corazones»  ──► mensaje ──►  el jugador
  en TikTok            (reglas del streamer)            {"action":"heal","value":48,"user":"Ana"}
                                                                      se cura y sale
                                                                      «Ana: +3 ♥»
```

HiveShock ya sabe hablar con TikTok y Twitch, aplicar las reglas del streamer y poner alertas en OBS. Lo único que
falta para un juego nuevo es que el juego **escuche esos mensajes y haga algo con ellos**. Eso es «integrar HiveShock».

## Palabras que vas a ver

### Sobre los juegos

| Palabra | Qué significa |
| --- | --- |
| **Código fuente** | El juego escrito en un lenguaje que las personas pueden leer (C, C++, C#…). Con él puedes cambiar lo que quieras. |
| **Compilar** | Convertir el código fuente en el programa que se ejecuta (`.exe` en Windows). Se hace con un compilador; los proyectos traen instrucciones («build»). |
| **Binario / ejecutable** | El programa ya compilado. Una máquina lo entiende; una persona, casi nada. |
| **Port** | Un juego de una consola (N64, PS1…) que funciona nativamente en PC, sin emulador. Ship of Harkinian (Ocarina of Time) o Starship (Star Fox 64) son ports. |
| **Decomp** (decompilación) | Un proyecto que reescribe a mano el juego original en C, con nombres legibles. Sobre un decomp se construyen los mejores ports. Ver [decomp vs. recomp](03-decomp-vs-recomp.md). |
| **Recomp** (recompilación estática) | Una herramienta que traduce automáticamente el código de máquina del juego a C. El resultado funciona, pero no se entiende. Ver [decomp vs. recomp](03-decomp-vs-recomp.md). |
| **Mod** | Un cambio a un juego que no es tuyo: un archivo extra que el juego (o un cargador) carga al arrancar. |
| **Cargador de mods** (*mod loader*) | Programa que se instala junto al juego y carga los mods: BepInEx y MelonLoader (juegos Unity), UE4SS (Unreal), SKSE (Skyrim)… |
| **Motor** (*engine*) | La base sobre la que se hizo el juego: Unity, Unreal, Godot, GameMaker… Decide qué cargador de mods sirve. |
| **ROM** | La copia del juego de consola. Los ports y recomps **no la incluyen**: cada jugador usa la suya. |
| **RAM / dirección de memoria** | Dónde guarda el juego sus datos mientras funciona. «La vida está en `0x800CCC90`» quiere decir que el número de vida vive en esa posición de memoria. |

### Sobre la comunicación

| Palabra | Qué significa |
| --- | --- |
| **TCP** | La forma más común de que dos programas se manden datos. Uno **escucha** y el otro **se conecta**. |
| **Puerto** | El «número de puerta» por el que escucha un programa. El juego escucha en el **43000**; HiveShock, en el 43001 y el 43002. |
| **127.0.0.1 / localhost** | «Este mismo ordenador». Si el juego escucha en 127.0.0.1, solo los programas de tu PC pueden mandarle efectos. |
| **Socket** | El objeto del código que representa una conexión TCP. |
| **JSON** | Un formato de texto para datos: `{"action":"heal","value":48}`. Cada efecto es **una línea** de JSON. |
| **Escape `\uXXXX`** | Cómo se escribe en JSON una letra especial. `José` es «José». Cualquier lector de JSON lo traduce solo. |

### Sobre cómo funciona un juego por dentro

| Palabra | Qué significa |
| --- | --- |
| **Frame** | Cada «foto» del juego. A 60 FPS, el juego actualiza todo 60 veces por segundo. |
| **Bucle principal** (*game loop*) | El código que se repite en cada frame: leer el mando, mover personajes, dibujar. Ahí se aplican los efectos. |
| **Hilo** (*thread*) | Una tarea que corre a la vez que otras. El juego tiene su hilo principal; el receptor de HiveShock usa otro para esperar mensajes **sin congelar el juego**. |
| **Cola** | Una fila: los efectos llegan, esperan su turno y el juego los saca de uno en uno cuando puede aplicarlos. |
| **Hook** (gancho) | Hacer que tu código se ejecute cuando el juego llama a una función suya. «Hookear la muerte del jugador» = enterarte cuando muere. |
| **Patch** (parche) | Reemplazar o modificar una función del juego. |

### Sobre HiveShock

| Palabra | Qué significa |
| --- | --- |
| **Efecto** | Algo que el directo le hace al juego: curar, congelar, soltar un enemigo. |
| **`action`** | El nombre del efecto que recibe el juego: `"heal"`, `"freeze"`… El juego decide qué hacer según este texto. |
| **Parámetro** | Un número que acompaña al efecto: cuánto cura (`value`), cuántos segundos dura (`duration`). |
| **Evento** | Un aviso que va del juego a HiveShock: «el jugador murió». |
| **Perfil** | Tres archivos que describen a HiveShock los efectos de un juego. Ver [PROFILES.md](../PROFILES.md). |
| **Modo Pruebas** | Un modo de HiveShock sin TikTok ni Twitch, para lanzar efectos a mano. |

## Lo que necesitas instalar (según el camino)

| Para… | Necesitas |
| --- | --- |
| Usar la herramienta del SDK (`hiveshock.py`) | [Python 3](https://www.python.org/downloads/) (en Windows, marca «Add Python to PATH» al instalarlo) |
| Abrir y editar código | Un editor: [Visual Studio Code](https://code.visualstudio.com/) sirve para todo |
| Un port de C/C++ | Lo que pida el README del port (normalmente Visual Studio o CMake + un compilador) |
| Un mod de Unity | El [SDK de .NET](https://dotnet.microsoft.com/download) y el cargador (BepInEx o MelonLoader) |
| Un mod con IA | Además de lo anterior, una IA que pueda leer tus archivos (Claude Code, Cursor, Copilot…) o, como mínimo, un chat |

## Cómo usar la terminal (lo justo)

La terminal (en Windows, **PowerShell**; en macOS y Linux, **Terminal**) es una ventana donde escribes órdenes.

1. Abre la carpeta del SDK en el explorador de archivos.
2. Windows: clic derecho en un espacio vacío → **Abrir en Terminal**. macOS: clic derecho en la carpeta →
   **Nuevo terminal en la carpeta**. Linux: clic derecho → **Abrir en una terminal**.
3. Escribe la orden y pulsa Enter. Por ejemplo:

```bash
python3 tools/hiveshock.py game
```

En Windows, si `python3` no funciona, usa `python` o `py`. Para parar una orden que se queda funcionando, pulsa
**Ctrl+C**.

Siguiente: [Elige tu camino](02-elige-tu-camino.md).
