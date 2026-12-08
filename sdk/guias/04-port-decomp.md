# 4. HiveShock en un port basado en un decomp

Para ports de C o C++: Ship of Harkinian, 2 Ship 2 Harkinian, Starship, Ghostship, SpaghettiKart, ports de sm64,
decomps de PC como el de Resident Evil… Si no sabes si tu port es un decomp, lee
[decomp vs. recomp](03-decomp-vs-recomp.md).

**Necesitas:** saber compilar el port siguiendo su README (si aún no lo compilas sin cambios, empieza por ahí), un
editor y Python para las pruebas.

## Paso 0: compila el port tal cual

Antes de tocar nada, compila el port y juega un minuto. Si falla, el problema es del entorno, no de HiveShock, y es
mucho más fácil de resolver ahora. Haz un commit (o una copia de la carpeta) para poder volver atrás.

## Paso 1: añade el receptor

Copia [`examples/cpp/hiveshock.hpp`](../examples/cpp/hiveshock.hpp) a la carpeta de código del port (por ejemplo,
`src/hiveshock/hiveshock.hpp`). Es un solo archivo y no necesita librerías.

- **C++:** inclúyelo en un archivo nuevo, `hiveshock_bridge.cpp`, y añade ese `.cpp` a la compilación. En CMake
  suele bastar con añadirlo a la lista de fuentes (`target_sources(<target> PRIVATE src/hiveshock/hiveshock_bridge.cpp)`)
  o, si el proyecto usa `file(GLOB ...)`, con ponerlo en una carpeta que ya se recorre.
- **Linux/macOS:** el receptor usa hilos; si el enlazado falla con `pthread`, añade `find_package(Threads)` y
  `target_link_libraries(<target> PRIVATE Threads::Threads)`. Casi todos los ports ya lo tienen.
- **Windows:** `hiveshock.hpp` enlaza `ws2_32` solo con MSVC. Con MinGW, añade `ws2_32` a las librerías.
- **El juego está en C, no en C++:** escribe el puente en C++ y expón funciones en C con `extern "C"` (ver el paso 3).

## Paso 2: encuentra los tres sitios clave

Abre el código y busca (en VS Code, **Ctrl+Shift+F**):

| Necesitas | Busca | Ejemplos reales |
| --- | --- | --- |
| **Un sitio que se ejecute cada frame** | `frame`, `update`, `GameLoop`, `Main_Update`, hooks del port | Ship of Harkinian y 2Ship: el hook `OnGameFrameUpdate` del *GameInteractor* |
| **Cuándo el jugador puede recibir efectos** | `pause`, `cutscene`/`Cs`, `gameMode`, `menu`, `IsPlayerInControl` | SoH: `GameInteractor::IsPlayerInControl()` (no en pausa, sin diálogo, sin cinemática, en partida) |
| **Lo que quieres cambiar** | `health`, `hp`, `lives`, `ammo`, `Spawn`, `Damage` | OoT: `gSaveContext.health` y `healthCapacity` (en 1/16 de corazón); enemigos con `Actor_Spawn(...)` |

Consejos:

- **Busca cómo lo hace el propio juego.** Para curar, busca qué hace el juego al coger un corazón; para soltar un
  enemigo, cómo lo crea una sala. Copiar al juego es lo más seguro.
- **Mira los menús de trucos del port.** Muchos ports tienen un menú de cheats o un *GameInteractor* con «curar»,
  «invencible», «soltar enemigo»… Son efectos de HiveShock casi hechos.
- **Las unidades no siempre son las que ves.** En Ocarina of Time un corazón es `16` de vida. Por eso existen `scale`
  y `unit` en `_params` (ver [PROFILES.md](../PROFILES.md#effectsjson)).

## Paso 3: escribe el puente

Un solo archivo con tres funciones: arrancar, cada frame y parar. Esqueleto completo (adapta los nombres marcados
con `TODO`):

```cpp
// src/hiveshock/hiveshock_bridge.cpp
#include "hiveshock.hpp"

#include <algorithm>
#include <cstdio>
#include <string>

// TODO: incluye los headers del port donde están la partida, el jugador, etc.
// #include "z64.h"

namespace {

hiveshock::Listener* gHive = nullptr;

// Efectos con duración: cuándo terminan (en frames).
int gInvincibleFrames = 0;
int gInvertFrames = 0;

constexpr int kFps = 20;  // TODO: los frames por segundo de la lógica del juego (OoT: 20)

// TODO: ¿puede el jugador recibir efectos ahora mismo?
bool PlayerCanReceiveEffects() {
    return true;  // p. ej. GameInteractor::IsPlayerInControl()
}

void Toast(const std::string& text) {
    std::printf("[HiveShock] %s\n", text.c_str());  // TODO: un aviso en pantalla del port
}

void Apply(const hiveshock::Effect& fx) {
    const std::string who = fx.user().empty() ? "Alguien" : fx.user();
    const std::string& a = fx.action();

    if (a == "heal") {
        int amount = static_cast<int>(fx.number("value", 16));
        amount = std::clamp(amount, 1, 320);                 // valida SIEMPRE, aunque HiveShock ya recorte
        // TODO: gSaveContext.health = std::min(gSaveContext.health + amount, (int)gSaveContext.healthCapacity);
        Toast(who + " te cura " + std::to_string(amount));
    } else if (a == "damage") {
        int amount = std::clamp(static_cast<int>(fx.number("value", 16)), 1, 320);
        // TODO: restar vida sin bajar de 1 si no quieres que mate
        Toast(who + " te quita " + std::to_string(amount));
    } else if (a == "invincible") {
        int seconds = std::clamp(static_cast<int>(fx.number("duration", 10)), 1, 120);
        gInvincibleFrames = std::min(gInvincibleFrames + seconds * kFps, 300 * kFps);  // suma, con tope
        // TODO: activar la invencibilidad
        Toast(who + ": invencible " + std::to_string(seconds) + " s");
    } else if (a == "clear_queue") {
        gHive->clear();
    } else {
        gHive->send_event("effect_rejected", {{"action", a}});
    }
}

void TickTimers() {
    if (gInvincibleFrames > 0 && --gInvincibleFrames == 0) {
        // TODO: desactivar la invencibilidad
    }
    if (gInvertFrames > 0 && --gInvertFrames == 0) {
        // TODO: controles normales
    }
}

}  // namespace

extern "C" void HiveShock_Start(void) {
    if (gHive) return;
    gHive = new hiveshock::Listener();  // 127.0.0.1:43000
    gHive->on_log = [](const std::string& m) { std::fprintf(stderr, "%s\n", m.c_str()); };
    if (!gHive->start()) {
        Toast("No se pudo abrir el puerto 43000. ¿Hay otro juego con HiveShock abierto?");
        delete gHive;
        gHive = nullptr;
    }
}

extern "C" void HiveShock_Stop(void) {
    delete gHive;  // el destructor cierra el puerto y los hilos
    gHive = nullptr;
}

// Llamar una vez por frame, desde el hilo del juego.
extern "C" void HiveShock_Frame(void) {
    if (!gHive) return;
    if (!PlayerCanReceiveEffects()) return;  // los efectos esperan en la cola
    TickTimers();
    hiveshock::Effect fx;
    int applied = 0;
    while (applied < 4 && gHive->poll(fx)) {  // como mucho 4 por frame: que no lleguen 50 de golpe
        Apply(fx);
        ++applied;
    }
}

// Llamar desde el código del juego cuando muere el jugador.
extern "C" void HiveShock_PlayerDied(void) {
    if (gHive) gHive->send_event("player_death");
}
```

Y en el código del juego:

```c
// Al arrancar el juego, o cuando el jugador active HiveShock en el menú:
HiveShock_Start();
// En la función que se ejecuta cada frame (o en el hook del port):
HiveShock_Frame();
// Donde el juego detecta la muerte del jugador:
HiveShock_PlayerDied();
// Al cerrar, o al desactivarlo en el menú:
HiveShock_Stop();
```

Si el juego está en C, declara estas funciones en un header (`void HiveShock_Frame(void);`) y añade el `.cpp` a la
compilación como en el paso 1.

## Paso 4: un interruptor en el menú

Ponle al port una opción **«Enable HiveShock», apagada por defecto**: al encenderla, `HiveShock_Start()`; al
apagarla, `HiveShock_Stop()`. Si el port tiene un sistema de opciones guardadas (CVars en los ports de
libultraship), úsalo para que se recuerde.

Recomendado además:

- Un interruptor por **categoría peligrosa** (borrar partida, muerte instantánea) apagado por defecto.
- Un **«Allow LAN»** apagado por defecto, para escuchar en `0.0.0.0` (`hiveshock::Listener hive(43000, true)`) si el
  streamer usa HiveShock en otro PC o en el móvil.
- Un contador de **efectos en cola** (`gHive->pending()`) en el menú: ayuda mucho a entender qué pasa.

## Paso 5: efectos más complejos

### Enemigos con el nombre del espectador

1. Busca la función que crea enemigos (`Actor_Spawn` en los decomps de Zelda) y llámala cerca del jugador.
2. Guarda el nombre (`fx.user()`) junto al enemigo creado y dibújalo encima si el port lo permite.
3. Pon un **tope de enemigos vivos creados por HiveShock**. Si no hay sitio, no apliques el efecto: déjalo en la cola
   con `gHive->peek(fx)` sin sacarlo, y vuelve a probar en el siguiente frame.
4. Si un enemigo no puede existir en esa sala (no está cargado su modelo, sala sin espacio), espera o descarta, y
   avisa a HiveShock con `spawn_waiting` o `spawn_failed` (ver [PROTOCOL.md](../PROTOCOL.md#eventos-de-la-cola-de-enemigos)).

### Efectos con duración

Guarda cuántos frames le quedan (como `gInvincibleFrames` arriba) y deshaz el efecto al llegar a cero. Decide qué
pasa si llega otro igual: **sumar con un tope** suele ser lo mejor. Si el jugador sale de la partida, apaga todos
los efectos temporales.

### Efectos que cambian la partida

Borrar partida, teletransportar, quitar objetos: hazlos **opcionales**, guarda antes si el juego lo permite y
pruébalos mucho. Un streamer que pierde 10 horas de partida no vuelve a usar tu port.

## Paso 6: el perfil

Crea la carpeta del perfil con un `effects.json` que tenga **exactamente** los `action` que entiende `Apply()`, y
revísala:

```bash
python3 tools/hiveshock.py check ruta/a/mi-port/
```

Detalles en [PROFILES.md](../PROFILES.md). Puedes guardar el perfil dentro del repositorio del port (por ejemplo,
`hiveshock/profile/`) para que viaje con él.

## Paso 7: prueba

Sigue la [guía de pruebas](09-probar-y-solucionar.md). Como mínimo: cada efecto una vez, 50 efectos seguidos, y
efectos durante pausa, cinemáticas, cargas y la pantalla de título.

## Errores típicos en ports

| Síntoma | Causa probable |
| --- | --- |
| El juego se cuelga al llegar un efecto | Estás aplicando efectos desde el hilo de red. Hazlo solo en `HiveShock_Frame()` |
| Crashea al curar en el menú de inicio | No hay partida cargada: `PlayerCanReceiveEffects()` debe devolver `false` ahí |
| Los efectos se aplican durante una cinemática y la rompen | Falta comprobar el estado de cinemática en `PlayerCanReceiveEffects()` |
| El enemigo aparece dentro de una pared | Usa la posición del jugador y una distancia corta; prueba en salas pequeñas |
| Funciona en Windows pero no compila en Linux | Falta enlazar los hilos (`Threads::Threads`) |
