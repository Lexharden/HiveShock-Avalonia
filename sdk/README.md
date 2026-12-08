# SDK de HiveShock

Haz que **cualquier juego reaccione a tu directo**: un regalo de TikTok cura al jugador, un follow suelta un
enemigo con el nombre del espectador, los bits de Twitch invierten los controles.

HiveShock (la app) ya se encarga de TikTok, Twitch, las reglas, los overlays de OBS y las colas. Tu juego solo
tiene que **recibir una línea de texto** como `{"action":"heal","value":48,"user":"Ana"}` y hacer algo con ella.
Sirve para ports de consola (decomps y recomps), mods de juegos de PC (Unity, Unreal…), emuladores y juegos propios.

## Por dónde empiezo

### «No sé programar»

1. [Conceptos básicos](guias/01-conceptos.md): qué es un port, un mod, un puerto, un JSON… en lenguaje normal.
2. [Elige tu camino](guias/02-elige-tu-camino.md): qué tipo de juego tienes y cuánto cuesta integrarlo.
3. [Hacerlo con IA](guias/08-con-ia.md): qué darle a la IA, qué pedirle paso a paso y cómo comprobar lo que hace.
4. [Probar y solucionar problemas](guias/09-probar-y-solucionar.md).

### «Sé programar un poco»

1. [Elige tu camino](guias/02-elige-tu-camino.md).
2. La guía de tu caso:
   - [Port con decomp](guias/04-port-decomp.md) (C/C++: Ship of Harkinian, Starship, sm64…).
   - [Mods de PC](guias/06-mods-pc.md) (Unity con BepInEx/MelonLoader, Unreal con UE4SS, emuladores, Godot,
     JavaScript, tu propio juego…).
3. [Diseñar buenos efectos](guias/07-disenar-efectos.md) y [Perfiles](PROFILES.md).
4. [Probar](guias/09-probar-y-solucionar.md) y [Publicar](guias/10-publicar.md).

### «Tengo experiencia»

- [PROTOCOL.md](PROTOCOL.md): el protocolo completo (puertos, formato, entrega, reintentos, eventos).
- [PROFILES.md](PROFILES.md) y los [esquemas JSON](schemas).
- [Decomp vs. recomp](guias/03-decomp-vs-recomp.md) y [Recomp](guias/05-recomp.md): integración con investigación de
  memoria, plugins de runtime y librerías nativas.
- Los receptores de [`examples/`](examples) para copiar.

### «Uso una IA para programar»

Dale [`llms.txt`](llms.txt): es todo el SDK resumido para un asistente de IA.

## Todas las guías

| # | Guía | Para quién |
| --- | --- | --- |
| 1 | [Conceptos básicos](guias/01-conceptos.md) | Principiantes |
| 2 | [Elige tu camino](guias/02-elige-tu-camino.md) | Todos |
| 3 | [Decomp vs. recomp](guias/03-decomp-vs-recomp.md): por qué uno es mucho más fácil | Todos los que trabajan con ports |
| 4 | [Port con decomp](guias/04-port-decomp.md) | C/C++ |
| 5 | [Recomp](guias/05-recomp.md) | Avanzado |
| 6 | [Mods de PC y juegos propios](guias/06-mods-pc.md): Unity, Unreal, emuladores, Godot, JavaScript… | C#, Lua, C++, JS |
| 7 | [Diseñar buenos efectos](guias/07-disenar-efectos.md) | Todos |
| 8 | [Hacerlo con IA](guias/08-con-ia.md) | Principiantes y cualquiera que use IA |
| 9 | [Probar y solucionar problemas](guias/09-probar-y-solucionar.md) | Todos |
| 10 | [Publicar](guias/10-publicar.md) | Todos |

Referencia: [PROTOCOL.md](PROTOCOL.md) · [PROFILES.md](PROFILES.md) · [schemas/](schemas) · [llms.txt](llms.txt)

## Qué hay en el SDK

| | |
| --- | --- |
| [tools/hiveshock.py](tools/hiveshock.py) | Herramienta (solo necesita Python): `game` hace de juego, `fire` lanza un efecto, `event` manda un evento, `check` revisa un perfil, `relay` hace de puente por archivo |
| [examples/cpp/hiveshock.hpp](examples/cpp/hiveshock.hpp) | Receptor para C++17 en un solo archivo (ports, plugins nativos, UE4SS C++, SKSE…) y un [ejemplo](examples/cpp/example.cpp) |
| [examples/csharp/HiveShockListener.cs](examples/csharp/HiveShockListener.cs) | Receptor para C# en un solo archivo (BepInEx, MelonLoader, Unity, .NET) |
| [examples/lua/hiveshock_file.lua](examples/lua/hiveshock_file.lua) | Lector para Lua sin sockets (UE4SS, emuladores…), junto con `hiveshock.py relay` |
| [schemas/](schemas) | Esquemas JSON de `profile.json`, `effects.json` y `gifts.json` |

## En 4 pasos (resumen)

1. **Recibe efectos en el juego** con el receptor de tu lenguaje y, cada frame, aplica los de la cola:

   ```cpp
   hiveshock::Listener hive;                      // puerto 43000
   hive.start();
   // cada frame, si el jugador puede recibir efectos:
   hiveshock::Effect fx;
   while (hive.poll(fx)) {
       if (fx.action() == "heal") player_heal(fx.number("value", 16));
   }
   ```

2. **Describe tus efectos** en un perfil (copia uno de [`profiles/`](../profiles)) y revísalo:
   `python3 tools/hiveshock.py check mi-juego/`.
3. **Instala el perfil** en la carpeta de perfiles de HiveShock ([cómo](PROFILES.md#instalar-un-perfil)).
4. **Prueba** con HiveShock en modo **Pruebas**: `python3 tools/hiveshock.py fire heal --user Ana`.

## Buenas prácticas (las cinco que más importan)

- Un **interruptor en el juego**, apagado por defecto, y otro para los efectos peligrosos.
- **Encola, no descartes:** en menús y cinemáticas, el efecto espera.
- **Pon topes:** enemigos vivos, duración acumulada, valores. El chat puede mandar 200 efectos en un minuto.
- **Enseña el nombre del espectador** en pantalla.
- **Nunca bloquees el hilo del juego** esperando la red, y nunca toques el juego desde el hilo de red.

Más en [Diseñar buenos efectos](guias/07-disenar-efectos.md).

## Ayuda y comunidad

Dudas, juegos nuevos y perfiles compartidos: [Discord de HiveShock](https://discord.gg/QTdQffuZF3). La lista de juegos
compatibles está en [hive.yafel.dev](https://hive.yafel.dev/hiveshock/).

## Licencia

Todo lo que hay en esta carpeta `sdk/` es [MIT](LICENSE): úsalo, cópialo y cámbialo en tus proyectos, también
comerciales. La app HiveShock es gratuita pero no es de código abierto.
