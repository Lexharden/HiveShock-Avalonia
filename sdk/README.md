# SDK de HiveShock

Haz que **cualquier juego reaccione a tu directo**: un regalo de TikTok cura al jugador, un follow suelta un
enemigo con el nombre del espectador, los bits de Twitch invierten los controles.

HiveShock (la app) ya se encarga de TikTok, Twitch, las reglas, los overlays de OBS y las colas. Tu juego solo
tiene que **recibir una línea JSON** y hacer algo con ella. Sirve para ports (decomps de N64, PS1…), mods de
Steam (BepInEx, MelonLoader, UE4SS…) y juegos propios.

## Qué hay aquí

| | |
| --- | --- |
| [PROTOCOL.md](PROTOCOL.md) | cómo habla HiveShock con el juego. **Empieza aquí** |
| [PROFILES.md](PROFILES.md) | cómo describir los efectos de tu juego (`profile.json`, `effects.json`, `gifts.json`) |
| [schemas/](schemas) | esquemas JSON de esos tres archivos, para el editor y los validadores |
| [tools/hiveshock.py](tools/hiveshock.py) | juego de prueba, lanzar efectos, mandar eventos y revisar un perfil |
| [examples/cpp/hiveshock.hpp](examples/cpp/hiveshock.hpp) | receptor para C++17 en un solo header (ports) |
| [examples/csharp/HiveShockListener.cs](examples/csharp/HiveShockListener.cs) | receptor para C# en un solo archivo (BepInEx, MelonLoader, Unity) |
| [llms.txt](llms.txt) | todo lo anterior resumido para pegarlo en una IA |

## En 4 pasos

**1. Recibe efectos en el juego.** Copia el receptor de tu lenguaje (o escribe uno: es un servidor TCP que lee
líneas JSON) y, cada frame, aplica los efectos de la cola:

```cpp
#include "hiveshock.hpp"
hiveshock::Listener hive;            // puerto 43000
hive.start();

// cada frame, cuando el jugador puede recibir efectos:
hiveshock::Effect fx;
while (hive.poll(fx)) {
    if (fx.action() == "heal") player_heal(fx.number("value", 16));
}
```

**2. Pruébalo sin HiveShock.** `hiveshock.py` hace de juego para que veas qué manda HiveShock y, al revés, te deja
probar tu juego desde la terminal:

```bash
python3 tools/hiveshock.py game                   # finge ser el juego (para ver los mensajes)
python3 tools/hiveshock.py fire heal --user Ana   # pide un efecto a HiveShock (modo Pruebas)
python3 tools/hiveshock.py event player_death     # finge que el juego avisa de una muerte
```

**3. Describe tus efectos** en una carpeta de perfil (copia uno de [`profiles/`](../profiles) y cámbialo) y
revísala:

```bash
python3 tools/hiveshock.py check mi-juego/
```

**4. Instala el perfil** en la carpeta de perfiles del usuario ([PROFILES.md](PROFILES.md#instalar-un-perfil)),
abre HiveShock, elige tu juego en **Inicio**, pon el modo **Pruebas** y pulsa **Probar sin conexión**. Lanza cada
efecto con `hiveshock.py fire` o con **Probar en el juego** en la página **Regalos**. Cuando funcione, conecta TikTok
o Twitch.

## Con IA

Si no programas o quieres ir rápido, dale a la IA (Claude, ChatGPT, Copilot…) el archivo [llms.txt](llms.txt) y
el código de tu juego o mod, y pídele algo como:

> Integra HiveShock en este juego siguiendo llms.txt. Quiero estos efectos: curar, quitar vida, invertir controles
> 10 segundos y crear un enemigo con el nombre del espectador. Genera también la carpeta del perfil.

Luego revisa el perfil con `hiveshock.py check` y prueba cada efecto en modo Pruebas antes de usarlo en directo.

## Buenas prácticas

- Un **interruptor en el juego** para activar HiveShock, desactivado por defecto, y otro aparte para los efectos
  que pueden arruinar la partida (borrar partida, muerte instantánea).
- **Encola, no descartes:** si el jugador está en un menú o una cinemática, el efecto espera.
- **Pon topes:** máximo de enemigos vivos, de duración acumulada, de velocidad… El chat puede mandar 200 efectos
  en un minuto.
- **Enseña el nombre del espectador** en pantalla. Es lo que hace que la gente participe.
- **Nunca bloquees el hilo del juego** esperando la red.

## Compártelo

¿Hiciste un juego compatible? Publica tu perfil junto a tu mod o port y cuéntalo en el
[Discord](https://discord.gg/QTdQffuZF3) para que salga en la lista de juegos de
[hive.yafel.dev](https://hive.yafel.dev/hiveshock/). Las dudas del SDK, también ahí.

## Licencia

Todo lo que hay en esta carpeta `sdk/` es [MIT](LICENSE): úsalo, cópialo y cámbialo en tus proyectos, también
comerciales. La app HiveShock es gratuita pero no es de código abierto.
