# 3. Decomp vs. recomp: por qué uno es mucho más fácil

Los dos sirven para jugar a un juego de consola en PC sin emulador, y por fuera se parecen: un ejecutable que usa tu
ROM. Por dentro son muy distintos, y esa diferencia decide cuánto cuesta añadir HiveShock.

## La idea en una frase

- Un **decomp** es el juego **reescrito por personas** en C legible: tiene nombres, estructuras y comentarios.
- Un **recomp** es el juego **traducido por una máquina** a C: funciona igual, pero no tiene nombres ni estructura;
  solo direcciones de memoria y operaciones sueltas.

Con un decomp **lees y cambias el juego**. Con un recomp **investigas el juego** y luego lo tocas desde fuera.

## Cómo se hace cada uno

### Decomp (decompilación)

Un equipo de personas toma el código de máquina del juego original y, función a función, escribe en C un código que
al compilarse produce **exactamente** los mismos bytes (por eso se llaman *matching decomps*). En el camino ponen
nombres a todo: funciones, variables, estructuras. Lleva años: los decomps de Super Mario 64 u Ocarina of Time fueron
el trabajo de muchas personas.

Después, un **port** (Ship of Harkinian, 2 Ship 2 Harkinian, Starship…) toma ese C, lo adapta a PC (gráficos
modernos, mando, resolución) y añade menús y mejoras.

### Recomp (recompilación estática)

Una herramienta (N64Recomp, PSXRecomp, XenonRecomp…) lee el código de máquina del juego y genera **automáticamente**
un C equivalente, instrucción por instrucción. Un *runtime* aporta lo que haría la consola: memoria, gráficos,
sonido, mando. El resultado se compila y funciona a velocidad nativa.

No necesita que alguien haya entendido el juego, y por eso existe para juegos sin decomp o con decomps incompletos.

## Cómo se ve el mismo código en cada uno

Curar al jugador **en un port con decomp** (Ocarina of Time, Ship of Harkinian):

```c
// El decomp sabe qué es todo: la partida, la vida, la vida máxima.
gSaveContext.health = MIN(gSaveContext.health + 48, gSaveContext.healthCapacity);
```

El mismo tipo de cosa **en código recompilado** se parece a esto:

```c
// Generado por la herramienta: registros de la consola y memoria por dirección.
void func_80023268(uint8_t* rdram, recomp_context* ctx) {
    ctx->r2 = MEM_H(0x0, ctx->r4);                 // ¿qué es r4? ¿qué es este número?
    ctx->r3 = ADD32(ctx->r2, 0x30);
    MEM_H(0x0, ctx->r4) = ctx->r3;
    ...
}
```

Para tocar la vida en un recomp hay que **descubrir** primero dónde está. En el mod de HiveShock para Resident Evil 3
(PSXRecomp), la vida del jugador se localizó así:

```c
#define RE3_HP      0x800CCC90u /* s16. Hallada con Ghidra y comprobada en el juego (experimento E2) */
#define RE3_HP_MAX  0x800CCC92u /* s16, 200 */
```

Cada una de esas líneas es horas de investigación: buscar el valor en memoria, comprobar que al cambiarlo el juego
lo respeta, ver qué rompe.

## Las diferencias que importan para HiveShock

| | Decomp (port) | Recomp |
| --- | --- | --- |
| **Encontrar la vida, los enemigos, el estado** | Buscar por nombre en el código: `health`, `Player`, `Actor_Spawn` | Investigar direcciones de RAM con Ghidra, visores de memoria y experimentos |
| **Saber si el jugador «está jugando»** | Suele haber funciones hechas (`IsPlayerInControl`, estado de la escena) | Hay que deducirlo de banderas en memoria (menú abierto, cinemática, muerte) |
| **Crear un enemigo** | Llamar a la función del juego (`Actor_Spawn(...)`) con sus parámetros documentados | Llamar a la función recompilada por su dirección y montar sus argumentos a mano, o escribir su estructura en memoria |
| **Abrir el puerto 43000** | Directamente en el código del port: es C/C++ normal con acceso al sistema | El código del juego corre «dentro» del runtime, sin acceso a red: hace falta una librería nativa o tocar el runtime |
| **Orden de bytes** | Lo gestiona el port | La memoria imita a la consola (N64 y otras son *big-endian*): usa las macros del runtime para leer y escribir |
| **Depurar** | Depurador normal (Visual Studio, gdb) con nombres | Nombres tipo `func_80023268`; hace falta un mapa de símbolos |
| **Cuando sale otra versión del juego** | Los nombres no cambian | Las direcciones pueden cambiar (otra región, otra revisión de la ROM) |
| **Quién puede hacerlo** | Quien sepa compilar y leer C | Quien sepa, además, investigar memoria y ensamblador |

### Por qué el decomp es más fácil, en resumen

1. **El trabajo duro ya está hecho.** Alguien pasó años poniendo nombre a cada variable. Tú solo buscas
   «health».
2. **Es tu código.** Lo cambias, lo compilas y lo depuras como cualquier programa de C o C++, y puedes usar
   `hiveshock.hpp` tal cual.
3. **Las funciones del juego se usan con normalidad.** Para soltar un enemigo, llamas a la misma función que usa el
   juego, con nombres y tipos.
4. **Hay ejemplos.** Los ports tienen comunidades, menús de trucos y sistemas como el *GameInteractor* de Ship of
   Harkinian, que ya hacen la mitad de los efectos que querrías.

### Por qué el recomp cuesta más (y cuándo compensa)

1. **No sabes qué es nada** hasta que lo investigas. Cada efecto empieza con «¿dónde está esto en memoria?».
2. **Tocas el juego desde fuera:** con hooks (ejecutar tu código cuando el juego llama a una función) y escrituras en
   memoria, no cambiando la función.
3. **La red no está a mano:** el código del juego no puede abrir sockets; hay que pasar por el runtime.
4. **Es más frágil:** un valor escrito en el momento equivocado puede corromper la partida.

Compensa cuando **no hay decomp** del juego, o cuando el recomp ya tiene una comunidad de mods activa (Zelda64Recomp,
Banjo-Kazooie: Recompiled) y un sistema de mods que te da hooks y nombres.

### Un caso intermedio: recomp con símbolos del decomp

Muchos recomps de N64 aprovechan un decomp parcial: el sistema de mods de N64Recomp, por ejemplo, permite escribir
mods en C usando los **nombres y estructuras del decomp** (`gSaveContext`, `Player`…). Si tu recomp tiene eso, la
investigación de memoria se reduce muchísimo, y el trabajo se parece más al de un decomp. Lo único que sigue siendo
distinto es la red.

## Qué hacer con cada uno

- **Port con decomp:** sigue [Port con decomp](04-port-decomp.md).
- **Recomp:** sigue [Recomp](05-recomp.md).
- **Ni uno ni otro** (juego de PC, emulador): [Mods de PC](06-mods-pc.md).

## Nota legal

Ni los decomps ni los recomps incluyen el juego: cada persona usa **su propia copia** (ROM, disco o ejecutable). No
distribuyas ROMs, ISOs ni archivos del juego con tu mod o tu port; distribuye solo tu código y tu perfil.
