# Protocolo HiveShock v0 (`json-line`)

Este documento describe cómo habla HiveShock con un juego. Es el protocolo que ya usan todos los ports actuales
(Ocarina of Time, Majora's Mask, Super Mario 64, Star Fox 64, Resident Evil…). Si tu juego cumple esto, funciona
con HiveShock sin tocar la app.

> **Versión:** v0, el valor `"protocol": "json-line"` de `profile.json`. Todo lo descrito aquí se mantendrá en
> versiones futuras de HiveShock: una versión nueva del protocolo será opcional y la v0 seguirá funcionando.

## Resumen en 30 segundos

```
 TikTok / Twitch ──► HiveShock ──(TCP 43000, una línea JSON por efecto)──► TU JUEGO
                         ▲                                                    │
                         └──────(TCP 43002, una línea JSON por evento)────────┘   (opcional)
```

1. **Tu juego abre un servidor TCP** en el puerto `43000`.
2. Por cada efecto, **HiveShock se conecta, escribe una línea JSON y cierra**: `{"action":"heal","value":4,"user":"Ana"}`.
3. Tu juego **guarda el efecto en una cola** y lo aplica cuando el jugador puede recibirlo.
4. *(Opcional)* Tu juego **avisa a HiveShock** de cosas como «el jugador murió», conectándose al puerto `43002`.

No hay handshake, ni respuesta, ni autenticación. Esa es toda la complejidad.

## Puertos

| Puerto | Quién escucha | Para qué | Se cambia en `profile.json` |
| --- | --- | --- | --- |
| `43000` | **el juego** | recibir efectos | `gamePort` |
| `43001` | HiveShock (solo `127.0.0.1`) | lanzar efectos de prueba sin un directo | `testPort` |
| `43002` | HiveShock (solo `127.0.0.1`) | recibir eventos del juego | `eventPort` |

- El juego debería escuchar en `127.0.0.1`. Si quieres que HiveShock en **otro equipo** (otro PC o el móvil
  Android) le mande efectos, ofrece una opción para escuchar en `0.0.0.0` (p. ej. «Allow LAN»), **desactivada por
  defecto**: cualquiera en la red podría mandar efectos.
- El puerto de eventos solo acepta conexiones del mismo equipo. Si el juego está en otro equipo, los efectos
  llegan pero los eventos no.
- Solo un juego con HiveShock puede estar abierto a la vez en el mismo puerto.

## Efectos: HiveShock → juego (puerto 43000)

### Cómo se entregan

- HiveShock abre **una conexión TCP nueva por efecto**, escribe **una sola línea** (JSON en UTF-8 terminado en
  `\n`), hace flush y **cierra**. No lee ninguna respuesta.
- Los efectos salen **de uno en uno y en orden**, con al menos **300 ms** entre uno y otro.
- Si no se puede conectar (el juego está cerrado o cargando), HiveShock **reintenta** con espera creciente (1 s, 2 s,
  4 s… hasta 10 s) durante un máximo de **10 minutos**. Los efectos de detrás esperan su turno: no se pierde el orden.
- Para HiveShock, un efecto está **entregado** cuando la línea se escribió en el socket. A partir de ahí, la
  responsabilidad es del juego.
- Si HiveShock se cerró con efectos aún sin entregar, **los vuelve a mandar al abrirse** (si no son muy viejos). Tu
  juego puede recibir un efecto un rato después de que se pidiera.

### Formato del mensaje

El mensaje es la entrada del efecto en `effects.json`, sin las claves que empiezan por `_`, con los parámetros que
haya elegido el streamer y con el nombre del espectador:

```jsonc
// effects.json
"heal_big": {
  "action": "heal",
  "value": 16,
  "_params": { "value": { "label": "Corazones", "unit": "hearts", "scale": 16, "min": 1, "max": 20, "step": 1 } }
}
```

```json
{"action":"heal","value":48,"user":"Ana"}
```

| Campo | Tipo | Siempre | Significado |
| --- | --- | --- | --- |
| `action` | string | por convención, sí | qué hacer. Es lo que tu juego mira para decidir el efecto. |
| `user` | string | no | nombre visible de quien lo provocó. Falta en pruebas sin espectador. |
| *(cualquier otro)* | número, string, bool | no | lo que pongas en `effects.json` (`value`, `duration`, `strength`…). |

Reglas para que tu juego no se rompa con versiones futuras:

- **Ignora los campos que no conozcas.** Pueden aparecer campos nuevos.
- **No confíes en el orden de los campos** ni en los espacios.
- **Decodifica los escapes `\uXXXX`.** HiveShock escapa todo lo que no es ASCII: `José 🐝` llega como
  `"José 🐝"` (emoji como par sustituto). Cualquier librería JSON lo hace sola.
- Los números enteros llegan sin decimales (`16`, no `16.0`); los demás, con hasta 6 decimales.
- Si tu juego dibuja el nombre de `user` en pantalla y su fuente no tiene esos caracteres, sustitúyelos tú.
- **Un `action` desconocido no es un error grave**: ignóralo y, si quieres, avisa con el evento `effect_rejected`
  (ver más abajo).

### Parámetros (`_params`)

`_params` le dice a la app qué campos puede ajustar el streamer y en qué rango. **No llega al juego.**

| Clave | Por defecto | Significado |
| --- | --- | --- |
| `label` | el nombre del campo | lo que ve el streamer, en español (la app lo traduce si lo conoce) |
| `unit` | `raw` | `raw` (unidad del juego), `seconds`, `hearts`… Es solo informativo, salvo por `scale` |
| `scale` | `1` | valor en el juego = valor en la app × `scale` (p. ej. 1 corazón = 16 de vida) |
| `min`, `max`, `step` | `0`, `100`, `1` | rango en la unidad de la app |

HiveShock recorta el valor al rango antes de enviarlo, pero **valida también en el juego**: un perfil editado a mano
puede mandar cualquier cosa.

### Qué debe hacer el juego con un efecto

```
hilo de red (no el del juego)                    hilo del juego, cada frame
──────────────────────────────                   ─────────────────────────────────────
aceptar conexión                                 si el jugador puede recibir efectos:
leer hasta '\n' o hasta que se cierre               sacar el primero de la cola
parsear el JSON                                     aplicarlo
meterlo en una cola (con lock)                   si no (menú, cinemática, carga, pausa):
cerrar                                              no hacer nada: siguen en la cola
```

- **Nunca bloquees el hilo del juego** esperando la red. Escucha en un hilo aparte o con sockets no bloqueantes.
- **Aplica en el hilo del juego**: tocar el estado del juego desde el hilo de red da crasheos difíciles de encontrar.
- **Encola en vez de descartar.** Un espectador que pagó un regalo espera ver su efecto, aunque llegue en una
  cinemática. Si un efecto lleva demasiado tiempo en cola (p. ej. 12 h), puedes descartarlo.
- **Limita lo que puede romper la partida**: un tope de enemigos vivos, de efectos simultáneos o de duración total.
  Los ports actuales tienen un presupuesto de enemigos y los que no caben esperan; ver
  [cola de enemigos](#eventos-de-la-cola-de-enemigos).
- **Ofrece un interruptor** en el juego para activar HiveShock (y, aparte, las categorías peligrosas como «borrar
  partida» o «muerte instantánea»). Desactivado, el juego no debería abrir el puerto.
- Muestra un aviso discreto con el efecto y el nombre: «Ana: +3 corazones». Es lo que el directo quiere ver.

### Acciones especiales recomendadas

No son obligatorias, pero si tu juego las tiene, usa estos nombres para que los perfiles se parezcan entre juegos:

| `action` | Qué hace |
| --- | --- |
| `clear_queue` | vacía los efectos que esperan en la cola del juego |
| `delete_save` / `wipe_save` | borra la partida (debe estar detrás de una opción del juego desactivada por defecto) |

## Eventos: juego → HiveShock (puerto 43002, opcional)

El juego se conecta a `127.0.0.1:43002` y escribe **una línea JSON por evento**, con el campo `event`. Puede dejar la
conexión abierta y escribir muchas líneas, o abrir una conexión por evento. Si HiveShock no está abierto, la
conexión falla: **reintenta en segundo plano, sin bloquear el juego**, y descarta los eventos viejos.

```json
{"event":"player_death"}
```

### Eventos que HiveShock entiende

| `event` | Campos | Qué hace HiveShock |
| --- | --- | --- |
| `player_death` | — | suma 1 al contador de muertes (overlay de OBS). Solo si `supportsDeathEvents` es `true` |
| `deaths_reset` | — | pone el contador de muertes a 0 |
| `save_deleted` | — | pone el contador a 0 y lo apunta en la actividad |

### Eventos de la cola de enemigos

Para juegos que crean enemigos con el nombre del espectador:

| `event` | Campos | Qué hace HiveShock |
| --- | --- | --- |
| `spawn_queue` | `pending`, `active`, `load`, `max` | muestra la cola de enemigos (esperando, vivos y carga). Mándalo solo cuando cambie |
| `spawn_waiting` | `action`, `user` | anota que ese enemigo espera a una sala donde exista |
| `spawn_failed` | `action`, `user`, `reason` | anota que no se pudo crear. `reason`: `no_space`, `not_resident`, `expired` u otro texto |
| `spawn_rejected` | `action`, `user` | anota que la cola del juego está llena y ese enemigo no se aceptó |

Cualquier otro evento se ignora sin error, así que puedes mandar los tuyos (`effect_applied`, `effect_rejected`,
`level_changed`…) aunque HiveShock aún no los use: las versiones futuras podrán aprovecharlos.

## Probar sin un directo (puerto 43001)

Con HiveShock **conectado**, cualquier programa del mismo equipo puede pedir un efecto del perfil activo. No hace
falta un directo: en **Inicio**, elige el modo **Pruebas** y pulsa **Probar sin conexión** (en la consola, `HiveShock --sdk`).

```json
{"code":"heal","viewer":"Ana","id":1}
```

HiveShock contesta `{"id":1,"status":0}` si lo encoló (`1` si el efecto no existe) seguido de un byte nulo `\0`, y lo
manda al juego como si viniera de un regalo. `python3 tools/hiveshock.py fire heal --user Ana` lo hace por ti.

## Lo que no hace la v0 (y llegará)

- El juego no puede decir a HiveShock **qué efectos tiene** ni **si aplicó uno**: la lista vive en `effects.json`.
- No hay versión ni identificación del juego en la conexión.

Esto lo resolverá la **v1**: el juego se conectará a HiveShock, anunciará sus efectos y confirmará cada uno. Será
opcional y compatible: un juego v0 seguirá funcionando igual.
