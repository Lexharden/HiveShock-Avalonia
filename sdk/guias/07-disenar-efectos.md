# 7. Diseñar buenos efectos

Que un efecto funcione no basta: tiene que ser **divertido de ver en directo**, **justo con el streamer** y **seguro
para su partida**. Estas reglas salen de los perfiles que ya usan streamers todos los días.

## Qué hace que un efecto funcione en directo

1. **Se ve al instante.** Un efecto que tarda o que no se nota («+2 % de daño») no lo disfruta nadie. Mejor «el
   jugador sale volando».
2. **Lleva el nombre de quien lo mandó.** «Ana te ha soltado 3 zombis» hace que Ana mande otro regalo. Ponlo en
   pantalla siempre que puedas; en los enemigos, encima de su cabeza.
3. **Dura poco.** El caos de 10–20 segundos es divertido; 5 minutos de controles invertidos aburren al streamer y al
   chat.
4. **Hay de los dos tipos.** Ayudas (curar, invencible, munición) y castigos (daño, enemigos, caos). El chat se divide
   en «salvar» y «hundir» al streamer, y eso es lo que hace que participen.
5. **Escala con el regalo.** Un regalo barato hace algo pequeño; uno caro, algo épico. Los parámetros (`_params`)
   dejan que el streamer ajuste cuánto.

## Categorías recomendadas

Usa estas categorías en los nombres (`labels`), con la forma `Categoría — Nombre`. Así se agrupan en la app y se
traducen solas:

| Categoría | Ejemplos | Notas |
| --- | --- | --- |
| **Ayuda** | curar, vida extra, invencible, munición, objetos | Siempre ten varias: los regalos baratos suelen ser ayudas |
| **Ataque** | daño, quitar objetos, veneno | Mejor si **no matan** directamente (dejar 1 de vida) |
| **Caos** | controles invertidos, terremoto, apagón, cámara loca, velocidad | Cortos (5–20 s) |
| **Enemigo / Enemigos** | soltar un enemigo con nombre, hordas | Con tope de vivos y cola |
| **Jefe** | un enemigo grande | Raro, caro, con tiempo de espera largo |
| **Objetos** | lluvia de objetos, rupias, monedas | Muy agradecidos en regalos baratos |
| **Mortal** | muerte instantánea, borrar partida | **Desactivados por defecto en el juego** |
| **Mensaje / Sonido** | un cartel, un susto | Gratis de implementar y muy efectivos |

## Reglas de seguridad (obligatorias)

- **Valida todos los valores en el juego.** Aunque HiveShock recorta los parámetros, un perfil editado a mano puede
  mandar `value: 99999`. Usa `clamp` siempre.
- **Nada de efectos permanentes sin querer.** Si el efecto tiene duración, guárdala y deshazla. Si el jugador sale de
  la partida o se carga otra, apaga los efectos temporales.
- **Tope de enemigos vivos** creados por HiveShock (los ports actuales usan un presupuesto de «carga» donde cada
  enemigo pesa 1–4). Los que no caben esperan en la cola, no se pierden.
- **Tope de duración acumulada.** Si llegan 50 «invertir controles 10 s», no son 500 segundos: suma con un máximo (por
  ejemplo, 60 s).
- **Lo peligroso, detrás de un interruptor** apagado por defecto: borrar partida, muerte instantánea, teletransportes
  que pueden dejar atascado al jugador, quitar objetos clave.
- **Nunca en menús, cinemáticas, cargas o la pantalla de título.** Espera.
- **Nada que pueda corromper la partida guardada** (escribir datos a medias, objetos imposibles).

## Cómo se combinan los regalos

Un espectador puede mandar un **combo** de 50 rosas. Según el perfil y las reglas del streamer, eso puede ser 1 efecto o
50 seguidos. Ten en cuenta:

- Los efectos de `singletonEffects` (como borrar partida) solo se lanzan **una vez** por combo.
- HiveShock manda los efectos con al menos 300 ms entre uno y otro, pero un directo con mucho chat puede mandar
  cientos en pocos minutos. Tu juego debe aguantarlo sin crashear ni volverse injugable.
- Un efecto con duración que llega mientras ya está activo: **suma** (con tope) o **reinicia**, pero decide uno y
  documéntalo en `helpNotes`.

## Parámetros: qué dejar ajustar

Expón con `_params` lo que el streamer querría cambiar según su directo:

| Efecto | Parámetro | Rango razonable |
| --- | --- | --- |
| Curar / dañar | `value` (con `scale` si el juego usa otra unidad) | 1 – vida máxima |
| Efectos temporales | `duration` (`unit: "seconds"`) | 3 – 60 |
| Enemigos | `count` | 1 – 5 |
| Empujones, velocidad | `strength` | según el juego |

No expongas parámetros técnicos que el streamer no entiende (ids internos, banderas). Esos van fijos en
`effects.json`.

## Nombres

- Cortos y claros: «Caos — Controles invertidos», no «Invierte el eje X e Y del stick izquierdo».
- En español en el perfil (la app traduce los conocidos). Los nombres propios del juego (Keese, Goomba, Nemesis) se
  quedan igual en todos los idiomas.
- Los ids (`invert`, `spawn_goblin`) en inglés y `snake_case`, y estables: si cambias un id, se rompen las reglas que
  el streamer ya configuró.

## `helpNotes`: lo que el streamer necesita saber

Escribe ahí, en pocas frases: cómo se activa HiveShock en el juego, cuándo esperan los efectos (menús, cinemáticas),
los límites (enemigos máximos), qué efectos son peligrosos y cómo se desactivan, y cualquier conflicto (otro juego
con el mismo puerto). Los perfiles oficiales de [`profiles/`](../../profiles) son buenos modelos.
