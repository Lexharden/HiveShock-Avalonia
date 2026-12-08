# 5. HiveShock en un recomp

Para juegos recompilados estáticamente: proyectos con N64Recomp (Zelda64Recomp, Banjo-Kazooie: Recompiled…),
PSXRecomp, XenonRecomp y similares. Antes, lee [decomp vs. recomp](03-decomp-vs-recomp.md): explica por qué aquí el
trabajo es sobre todo **investigar la memoria del juego**.

**Necesitas:** saber C, compilar el recomp o su plantilla de mods, y paciencia para investigar. No es un buen
primer proyecto si estás aprendiendo.

## Las dos partes de un recomp

```
 ┌──────────────────────────── ejecutable del recomp ─────────────────────────────┐
 │                                                                                 │
 │  RUNTIME (C/C++ nativo)                 JUEGO RECOMPILADO ("guest")             │
 │  gráficos, sonido, mando, archivos,     el código original traducido;           │
 │  RED, hilos, menús                      ve solo la memoria de la consola        │
 │                                         (rdram), sin acceso al sistema          │
 └─────────────────────────────────────────────────────────────────────────────────┘
```

- El **runtime** es C/C++ normal: puede abrir sockets y crear hilos. Ahí vive el receptor de HiveShock.
- El **juego** es código traducido que lee y escribe la memoria emulada de la consola. Ahí está la vida, los
  enemigos y el estado.

Integrar HiveShock es **unir las dos partes**: el runtime recibe los efectos y, una vez por frame, los aplica sobre la
memoria del juego.

## Elige cómo entrar

| Opción | Cuándo | Cómo |
| --- | --- | --- |
| **A. Plugin en el runtime** | El recomp es de código abierto y puedes compilarlo, o tiene un sistema de plugins nativos | Añades `hiveshock.hpp` al runtime y registras una función que se llame cada frame y lea/escriba la memoria del juego |
| **B. Mod del recomp + librería nativa** | El recomp tiene sistema de mods (como los `.nrm` de N64Recomp) que permite cargar librerías nativas | El mod (en C, compilado para la consola) hookea el juego y llama a una librería nativa (DLL/.so) que hace la red con `hiveshock.hpp` |

Los dos funcionan. **A** es más directo y es como está hecho el mod de HiveShock para Resident Evil 3 (PSXRecomp).
**B** permite distribuir el mod sin recompilar el juego, que es como se reparten los mods de Zelda64Recomp o
Banjo-Kazooie: Recompiled.

> Los nombres exactos de macros, archivos y opciones (manifiestos `mod.toml`, macros de hooks, registro de plugins)
> cambian entre recomps y versiones. Usa siempre la plantilla oficial de mods de tu recomp y su documentación como
> referencia; aquí está el método, que es el mismo en todos.

## Paso 1: investiga antes de programar

Haz una lista de los efectos que quieres y, para cada uno, averigua **qué hay que leer o escribir**. Es el 80 % del
trabajo.

### ¿Hay un decomp, aunque sea parcial?

Búscalo primero. Si existe, te da nombres de funciones, estructuras y direcciones (en sus archivos de símbolos,
`symbol_addrs.txt`, `.map` o headers). Los sistemas de mods de N64Recomp, por ejemplo, permiten escribir mods con los
nombres del decomp, como si fuera un port. Si lo tienes, el trabajo se parece al de un [port con decomp](04-port-decomp.md).

### Si no hay decomp: buscar valores en memoria

1. **Busca el valor.** Con un emulador que tenga buscador de memoria (o un buscador tipo Cheat Engine sobre el
   recomp), busca tu vida actual; recibe daño; busca el nuevo valor entre los resultados. Repite hasta quedarte con
   una o dos direcciones.
2. **Compruébalo escribiendo.** Cambia el valor y mira si el juego lo respeta (la barra de vida cambia, no vuelve al
   valor anterior al siguiente frame, no crashea al guardar).
3. **Busca el «máximo» y las banderas cercanas.** La vida máxima, el estado (veneno), si está muriendo… suelen estar
   al lado.
4. **Entiende el código con Ghidra.** Con la dirección, Ghidra (con el cargador de la consola) muestra qué funciones la
   leen y la escriben: así encuentras «la función que aplica daño» o «la que crea enemigos».
5. **Encuentra «el jugador puede recibir efectos».** Busca banderas que cambian al abrir un menú, en la pantalla de
   título, en una cinemática y al morir. Sin esto, los efectos romperán escenas.

### Documenta cada dirección

Pon **todas** las direcciones en **un solo archivo**, cada una con su tipo y la prueba de que es correcta. Así lo
hace el mod de RE3:

```c
/* re3_game.h: el ÚNICO archivo con direcciones. S = estática (Ghidra), D = comprobada en el juego. */
#define RE3_FLAGS      0x800CC858u /* u32. 0x20000000 pantalla de título [D]; 0x20000 petición de muerte [S+D E6] */
#define RE3_MENU_OPEN  0x800C7961u /* u8, distinto de 0 con cualquier menú abierto [D] */
#define RE3_HP         0x800CCC90u /* s16, vida del jugador; el juego respeta lo que se escribe [D E2] */
#define RE3_HP_MAX     0x800CCC92u /* s16, 200 */
```

Cuando algo falle dentro de seis meses, este archivo es lo que te salvará.

## Paso 2: lee y escribe la memoria del juego correctamente

- **Usa las funciones o macros del runtime** para acceder a la memoria del juego (en N64Recomp, macros tipo
  `MEM_W`/`MEM_H`/`MEM_B` sobre `rdram`; en otros recomps, funciones de lectura y escritura). No hagas casting de
  punteros a mano: la memoria emulada puede estar en otro orden de bytes que el de tu PC.
- **Respeta el tamaño y el signo** (`s16`, `u8`, `u32`): escribir 4 bytes donde había 2 pisa el dato de al lado.
- **Valida los punteros** que leas de la memoria del juego antes de seguirlos (que caigan dentro de la RAM de la
  consola, como hace el mod de RE3 con su lista de entidades).

## Paso 3: el receptor y el frame

En el runtime (opción A) o en la librería nativa (opción B):

```cpp
#include "hiveshock.hpp"

static hiveshock::Listener* gHive = nullptr;

// El jugador activa HiveShock en el menú del recomp o del launcher.
void hs_activate() {
    if (!gHive) {
        gHive = new hiveshock::Listener();
        if (!gHive->start()) { delete gHive; gHive = nullptr; }
    }
}

// Se llama una vez por frame (VBlank, o un hook al bucle principal del juego), en el hilo del juego.
void hs_frame() {
    if (!gHive) return;
    hiveshock::Effect fx;
    for (int i = 0; i < 4 && gHive->peek(fx); ++i) {
        if (!player_can_receive_effects()) break;  // menú, cinemática, título, muriendo: esperar
        Result r = apply(fx);                       // lee y escribe la memoria del juego
        if (r == Result::Deferred) break;           // este efecto aún no se puede (p. ej. enemigo de otra sala)
        gHive->poll(fx);                            // aplicado o descartado: sacarlo de la cola
    }
}
```

Puntos importantes, aprendidos en los mods de recomp de HiveShock:

- **El frame es tu único momento seguro.** Lee y escribe la memoria del juego solo desde la función de cada frame.
  Nunca desde el hilo de red.
- **«Aún no» no es «nunca».** Si un efecto no puede aplicarse ahora, déjalo **al principio** de la cola (con `peek`, o
  volviéndolo a meter delante) y sigue en el siguiente frame. Así se mantiene el orden.
- **Al reiniciar o cerrar la emulación, no toques la memoria del juego.** Vacía tu estado y la cola.
- **Si el recomp tiene save states o rebobinado:** al cargar uno, la memoria cambia de golpe. Resincroniza tu estado
  (efectos congelados, contadores) y no emitas eventos falsos (una «muerte» que no ocurrió).
- **Un comando de diagnóstico** (cuántos efectos aplicados, en espera, descartados) ahorra horas de depuración.

## Paso 4: llamar a funciones del juego (enemigos, sonidos, objetos)

Escribir un número en memoria basta para la vida o la munición. Para crear un enemigo o reproducir un sonido hay que
**llamar a una función del juego**:

- **Con decomp o símbolos:** el sistema de mods te deja llamarla por su nombre, como en un port.
- **Sin símbolos:** llámala por su dirección con el mecanismo del runtime para invocar funciones recompiladas, y
  prepara sus argumentos como lo hace el propio juego (mira en Ghidra una llamada existente y cópiala).
- **Alternativa más segura:** aprovechar algo que el juego ya hace. Por ejemplo, para matar al jugador, el mod de RE3
  activa la **petición de muerte** del propio juego (una bandera) en lugar de poner la vida a cero; así el juego hace
  su game over normal.

## Paso 5: eventos, perfil y pruebas

- **Muerte:** detecta el paso de «vivo» a «muerto» cada frame (comparando con el frame anterior) y manda
  `player_death` una sola vez.
- **Perfil:** igual que en cualquier otro caso ([PROFILES.md](../PROFILES.md)). Revísalo con
  `python3 tools/hiveshock.py check`.
- **Pruebas:** [guía de pruebas](09-probar-y-solucionar.md), con atención especial a guardar, cargar partida,
  save states, cambio de sala y pantalla de título.

## Opción B en detalle: mod + librería nativa

Si tu recomp tiene un sistema de mods con librerías nativas:

1. **La librería nativa** (`hiveshock_bridge.dll` / `.so` / `.dylib`) incluye `hiveshock.hpp` y exporta funciones
   sencillas en C: `bridge_start()`, `bridge_poll(char* buffer, int size)` (copia la siguiente línea JSON o devuelve
   0), `bridge_send_event(const char* json)`, `bridge_stop()`. Compílala para cada sistema que quieras soportar.
2. **El mod** (C compilado para la consola) declara esas funciones como importadas de la librería, según el
   manifiesto de tu recomp. En un hook que se ejecute cada frame, llama a `bridge_poll`, interpreta la línea (con un
   lector de JSON mínimo, como el de `hiveshock.hpp`, o pidiendo a la librería que te dé ya los campos), comprueba si el
   jugador puede recibir el efecto y lo aplica con las funciones y estructuras del juego.
3. **Cuidado con los punteros** entre el mod y la librería: el mod vive en la memoria de la consola. Pasa buffers que
   el runtime traduzca (según la documentación de tu recomp) o valores simples (enteros), no punteros nativos.
4. Distribuye el mod y las librerías juntos, y el perfil aparte (ver [Publicar](10-publicar.md)).

## Emuladores

Un juego en un emulador con scripts Lua es parecido a un recomp sin decomp: direcciones de RAM, investigación y
escrituras en memoria. La diferencia es que el script suele poder leer archivos pero no abrir sockets, y por eso se
usa el **puente por archivo**. Lo explica [Mods de PC → Emuladores](06-mods-pc.md#emuladores).
