# 8. Hacerlo con IA (aunque no sepas programar)

Una IA puede escribir casi todo el código de una integración. Lo que no puede hacer por ti es **probarla en tu
juego** y **decidir qué está bien**. Esta guía te dice cómo trabajar con ella para que el resultado funcione.

## Qué necesitas

- **El proyecto en tu PC:** el código del port (que ya compile siguiendo su README) o el proyecto del mod con el
  cargador instalado (ver [Mods de PC](06-mods-pc.md)).
- **Una IA que pueda leer tus archivos.** Lo ideal es un asistente de programación que trabaje sobre la carpeta del
  proyecto (Claude Code, Cursor, GitHub Copilot en VS Code…): lee el código, busca, edita y compila. Con un chat
  normal también se puede, pero tendrás que copiar y pegar archivos tú.
- **El archivo [`llms.txt`](../llms.txt)** del SDK: resume todo lo que la IA necesita saber de HiveShock.
- **HiveShock** instalado, para probar en modo Pruebas.

## Elige bien el primer proyecto

La IA funciona mejor cuando el juego tiene nombres legibles y documentación:

| Bien para empezar | Difícil con IA |
| --- | --- |
| Port con decomp que ya compila | Recomps sin decomp |
| Juego de Unity (Mono) con BepInEx | Unity IL2CPP |
| Tu propio juego | Emuladores (direcciones de RAM) |

En los «difíciles», la IA **inventa direcciones de memoria y nombres** que no existen. Ahí hace falta investigar
(ver [Recomp](05-recomp.md)), y eso no se puede delegar del todo.

## El proceso, paso a paso

No le pidas todo de una vez. Ve por pasos y **prueba cada uno** antes de seguir.

### 1. Que entienda el proyecto

> Lee `llms.txt` (te lo adjunto / está en `sdk/llms.txt`). Después explora este proyecto y dime: en qué lenguaje
> está, cómo se compila, dónde está el bucle principal del juego, dónde se guarda la vida del jugador y cómo sabe el
> juego si está en pausa, en un menú o en una cinemática. No cambies nada todavía.

Comprueba que lo que dice tiene sentido: pídele que te enseñe **las líneas exactas** donde lo encontró.

### 2. Solo el receptor

> Añade el receptor de HiveShock (`sdk/examples/cpp/hiveshock.hpp` o `HiveShockListener.cs`, según el lenguaje)
> siguiendo llms.txt. Por ahora solo: arrancarlo al iniciar el juego, y en cada frame sacar los efectos de la cola y
> escribirlos en el log. No apliques ningún efecto todavía. Dime cómo compilarlo.

Compila, abre el juego y, con HiveShock en modo Pruebas, lanza un efecto. Si sale en el log, la comunicación funciona.
Si no, pasa directamente a [Probar y solucionar problemas](09-probar-y-solucionar.md).

### 3. Un efecto

> Implementa el efecto `heal`: suma `value` a la vida sin pasar del máximo. Aplícalo solo cuando el jugador pueda
> recibirlo (no en menús, pausa, cinemáticas ni pantalla de título). Valida el valor con un mínimo y un máximo.

Pruébalo en partida, en el menú de pausa y en la pantalla de título. Solo cuando funcione bien en los tres, sigue.

### 4. El resto de efectos, de uno en uno

> Ahora `freeze` con `duration` en segundos: si llega otro mientras está activo, suma el tiempo con un tope de 60 s.
> Al terminar, todo debe volver a la normalidad, también si el jugador sale de la partida.

### 5. Eventos

> Cuando el jugador muera, manda el evento `player_death` a HiveShock (una sola vez por muerte).

### 6. El perfil

> Crea la carpeta del perfil (`profile.json`, `effects.json`, `gifts.json`) siguiendo llms.txt, con exactamente los
> efectos que implementaste. Nombres en español con la forma «Categoría — Nombre». No inventes ids de regalos de TikTok.

Revísalo tú:

```bash
python3 tools/hiveshock.py check ruta/a/mi-perfil
```

### 7. Un interruptor

> Añade una opción en el menú del juego para activar o desactivar HiveShock, apagada por defecto, y otra para los
> efectos peligrosos.

## Cómo saber si la IA lo hizo bien

Pídele que te explique y comprueba estos puntos (son los errores más comunes de las IAs con HiveShock):

| Comprueba que… | Por qué |
| --- | --- |
| Los efectos se aplican **en el hilo del juego** (Update, el frame, el bucle principal), no donde se recibe la conexión | Aplicarlos desde el hilo de red cuelga o corrompe el juego |
| Nada **espera la red** en el hilo del juego | Si no, el juego se congela cuando HiveShock está cerrado |
| No se inventó campos del protocolo (respuestas, «handshake», tokens) | HiveShock no espera respuesta: solo manda líneas JSON |
| Hay **límites** (`clamp`, máximos de enemigos y de duración) | Un directo grande manda cientos de efectos |
| Los efectos **esperan** en menús y cinemáticas en vez de perderse | El espectador que pagó quiere ver su efecto |
| Los ids de `effects.json` coinciden con los `action` del código | Si no, «no pasa nada» al lanzar el efecto |

## Cuando algo falla

Dale a la IA **la información exacta**, no un resumen:

- El **error de compilación completo**, copiado tal cual.
- El **log** del juego y el de HiveShock (Diagnóstico → registro) justo cuando lanzas el efecto.
- Qué hiciste, qué esperabas y qué pasó: «Lancé `heal` desde HiveShock en modo Pruebas durante la partida; en el log
  sale `[HiveShock] heal` pero la vida no cambia».

Y si la IA da vueltas sin arreglarlo, pide ayuda en el [Discord](https://discord.gg/QTdQffuZF3) con esa misma
información.

## Lo que no debes pedirle

- Saltarse anti-trampas o modear juegos online.
- Distribuir partes del juego (ROMs, assets, ejecutables).
- Que «adivine» direcciones de memoria: tienen que salir de una investigación o de un decomp.
