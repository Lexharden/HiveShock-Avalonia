# 2. Elige tu camino

Hay muchas formas de meter HiveShock en un juego. La correcta depende de **qué juego es y cómo está hecho**. Busca
tu caso en la tabla.

| Tengo… | Camino | Dificultad | Guía |
| --- | --- | --- | --- |
| Un **port basado en un decomp** (Ship of Harkinian, 2 Ship 2 Harkinian, Starship, SpaghettiKart, sm64 port…) | Añadir el receptor al código del port y compilarlo | ★★☆☆☆ si sabes compilar | [Port con decomp](04-port-decomp.md) |
| Un **juego de Unity** de Steam (carpeta `<Juego>_Data`) | Mod con BepInEx o MelonLoader en C# | ★★☆☆☆ (Mono) · ★★★★☆ (IL2CPP) | [Mods de PC](06-mods-pc.md#unity) |
| Un **juego de Unreal** (carpeta `Engine` o archivos `.pak`) | Mod con UE4SS (Lua + puente, o C++) | ★★★☆☆ | [Mods de PC](06-mods-pc.md#unreal-engine) |
| Un juego con **script extender o SDK de mods** (Skyrim, Fallout, Minecraft, juegos de Source…) | Plugin en el lenguaje del juego | ★★★☆☆ | [Mods de PC](06-mods-pc.md#otros-juegos-y-motores) |
| Un **recomp** (Zelda64Recomp, Banjo-Kazooie: Recompiled, proyectos con N64Recomp o PSXRecomp…) | Mod del recomp + librería nativa, o cambiar el runtime | ★★★★☆ | [Recomp](05-recomp.md) |
| Un juego **en un emulador** con scripts Lua | Script con direcciones de RAM + puente por archivo | ★★★★☆ | [Mods de PC](06-mods-pc.md#emuladores) |
| **Mi propio juego** (Godot, Unity, GameMaker, motor propio…) | Añadir el receptor a tu código | ★☆☆☆☆ | [Mods de PC](06-mods-pc.md#tu-propio-juego) |
| Un juego **online o con anti-trampas** (Fortnite, Valorant, juegos con Easy Anti-Cheat…) | **No lo hagas.** Pueden banear la cuenta del streamer | — | — |

¿No sabes cuál es tu caso? Mira la carpeta del juego:

- `<Nombre>_Data/` y `UnityPlayer.dll` → **Unity**. Si además hay `GameAssembly.dll`, es Unity **IL2CPP** (más difícil).
- `Engine/` y `<Nombre>/Content/Paks/*.pak` → **Unreal Engine**.
- Un port de consola con el código en GitHub → mira su README: casi siempre dice si se basa en un **decomp** o en
  un **recomp**.
- `data.win` → **GameMaker**. `www/js/` → **RPG Maker MV/MZ**. `.pck` → **Godot**.

## ¿Y si no sé programar?

Se puede, con ayuda de una IA, pero conviene elegir bien el primer proyecto:

1. **Lo más fácil:** un juego de **Unity (Mono)** con BepInEx, o **un port con decomp que ya compila** siguiendo su
   README. Son los caminos con más documentación y donde la IA se equivoca menos.
2. **Evita al principio:** recomps, emuladores y Unity IL2CPP. Necesitan buscar direcciones de memoria, y eso es
   trabajo de investigación, no de escribir código.

Lee [Hacerlo con IA](08-con-ia.md): explica qué darle a la IA, qué pedirle paso a paso y cómo comprobar lo que hace.

## Lo que todos los caminos tienen en común

Da igual el camino: el trabajo siempre son estas cinco piezas.

```
1. RECIBIR    un receptor TCP en el puerto 43000 que mete los efectos en una cola
2. ESPERAR    no aplicar nada mientras el jugador no puede recibirlo (menús, cargas, cinemáticas)
3. APLICAR    en el hilo del juego, sacar cada efecto de la cola y hacer lo que pide su "action"
4. AVISAR     (opcional) mandar "player_death" y otros eventos a HiveShock
5. DESCRIBIR  un perfil (profile.json, effects.json, gifts.json) para que HiveShock sepa qué efectos hay
```

Las piezas 1 y 4 ya están hechas en el SDK (receptores de C++, C# y Lua). La 5 es rellenar archivos JSON. **El trabajo
de verdad está en la 2 y la 3**: saber cuándo el jugador «está jugando» y cómo se cura, se daña o aparece un enemigo
en *ese* juego. Eso es lo que cambia de un camino a otro.

Siguiente: si tu juego es un port de consola, lee primero [decomp vs. recomp](03-decomp-vs-recomp.md).
