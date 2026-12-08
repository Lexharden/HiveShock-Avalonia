# Perfiles de juego

Un **perfil** le dice a HiveShock qué efectos tiene tu juego y cómo mandárselos. Es una carpeta con tres archivos:

```
mi-juego/
├── profile.json   nombre del juego, puertos y textos       → schemas/profile.schema.json
├── effects.json   los efectos y lo que se envía al juego   → schemas/effects.schema.json
└── gifts.json     regalos de ejemplo (el streamer los cambia) → schemas/gifts.schema.json
```

Los tres son obligatorios; sin uno de ellos HiveShock no muestra el perfil. Los perfiles oficiales están en
[`profiles/`](../profiles) y son el mejor ejemplo.

## Instalar un perfil

Copia la carpeta en la carpeta de perfiles del usuario y reinicia HiveShock:

| Sistema | Carpeta |
| --- | --- |
| Windows | `%LOCALAPPDATA%\HiveShock\profiles\` |
| macOS | `~/Library/Application Support/HiveShock/profiles/` |
| Linux | `~/.local/share/HiveShock/profiles/` |

El perfil sale en **Inicio → Juego**. Las actualizaciones de HiveShock no lo tocan. Si su `id` coincide con el de un
perfil oficial, gana el oficial: usa un `id` propio.

## `profile.json`

```json
{
  "id": "mi-juego",
  "displayName": "Mi Juego (Mi Port)",
  "description": "Activa HiveShock en Opciones → HiveShock.",
  "gamePort": 43000,
  "testPort": 43001,
  "eventPort": 43002,
  "protocol": "json-line",
  "supportsDeathEvents": true,
  "enemyEffects": ["spawn_goblin"],
  "singletonEffects": ["delete_save"],
  "labels": {
    "heal": "Ayuda — Curar",
    "spawn_goblin": "Enemigo — Goblin"
  },
  "helpNotes": "Los efectos esperan en cola durante las cinemáticas."
}
```

| Campo | Por defecto | Para qué |
| --- | --- | --- |
| `id` | el nombre de la carpeta | identificador único: minúsculas, números y guiones |
| `displayName` | `id` | nombre en la app. Lo que va entre paréntesis (el port) se oculta donde no cabe |
| `description` | — | una línea: cómo se activa HiveShock en el juego |
| `gameHost` | `127.0.0.1` | equipo del juego. El streamer lo cambia en la app; déjalo así |
| `gamePort` / `testPort` / `eventPort` | `43000` / `43001` / `43002` | ver [PROTOCOL.md](PROTOCOL.md#puertos). No los cambies sin motivo |
| `protocol` | `json-line` | siempre `json-line` (protocolo v0) |
| `supportsDeathEvents` | `true` | si el juego manda `player_death` (contador de muertes) |
| `supportsDeleteSave` | `false` | si el juego tiene un efecto que borra la partida |
| `supportsRescue` | `false` | reservado |
| `labels` | — | nombre visible de cada efecto (por id o por `action`) |
| `enemyEffects` | `[]` | efectos que crean enemigos: salen primero en las listas |
| `singletonEffects` | `delete_save`, `wipe_save`, `nuke_save`, `new_run` | efectos que se lanzan **una sola vez** aunque llegue un combo de 50 regalos |
| `helpNotes` | — | ayuda larga para el streamer: requisitos, límites, qué esperar |

### Nombres de los efectos (`labels`)

- Escríbelos en **español**, con la forma `Categoría — Nombre` (`Ayuda — Curar`, `Caos — Terremoto`,
  `Enemigo — Goblin`). Así se agrupan en las listas.
- La app los traduce al inglés y al portugués si conoce el texto o la categoría; si no, se ven tal cual. Los
  nombres propios (`Goblin`) no se traducen.
- Si un efecto no tiene label, se muestra su `action` con espacios (`spawn goblin`).

## `effects.json`

Un objeto donde cada clave es el **id del efecto** (lo que el streamer asigna a un regalo) y cada valor es **el
mensaje que recibirá el juego**:

```json
{
  "heal": {
    "action": "heal",
    "value": 16,
    "_params": {
      "value": { "label": "Corazones", "unit": "hearts", "scale": 16, "min": 1, "max": 20, "step": 1 }
    }
  },
  "freeze": {
    "action": "freeze",
    "duration": 5,
    "_params": {
      "duration": { "label": "Segundos", "unit": "seconds", "min": 1, "max": 30, "step": 1 }
    }
  },
  "spawn_goblin": { "action": "spawn", "enemy": "goblin" }
}
```

- **Varios ids pueden compartir `action`** con valores distintos (`spawn_goblin` y `spawn_orc` con
  `"action": "spawn"`). El juego solo ve el mensaje.
- Las claves que empiezan por `_` (`_params`, `_comment`…) **no se envían**. Un id que empieza por `_` no se puede usar.
- Los valores deben ser números, textos o booleanos. Evita objetos y listas: no todas las pantallas de la app los
  editan bien.
- `_params` hace que el streamer pueda ajustar ese campo; ver [PROTOCOL.md](PROTOCOL.md#parámetros-_params). Solo
  admite números: un campo booleano se deja fijo, sin `_params`.

### Ids y `action`: convenciones

Usa `snake_case` en inglés. Reutiliza estos nombres si tu juego tiene el efecto, para que los perfiles se parezcan:

| Tipo | Ejemplos |
| --- | --- |
| Ayuda | `heal`, `full_heal`, `extra_life`, `invincible`, `give_item`, `ammo` |
| Ataque | `damage`, `insta_kill`, `poison`, `steal_item` |
| Caos | `invert`, `drunk`, `shake`, `blackout`, `hide_hud`, `slow`, `fast`, `freeze` |
| Enemigos | `spawn_<nombre>` o `"action": "spawn"` con un campo `enemy` |
| Partida | `clear_queue`, `delete_save` |

## `gifts.json`

Son las **reglas de ejemplo** con las que arranca el perfil: qué regalo de TikTok lanza qué efecto. El streamer las
cambia desde la app, así que basta con unas pocas que tengan sentido:

```json
{
  "gifts": [
    { "gift": "Rose", "id": "5655", "effect": "heal", "what": "Curar" },
    { "gift": "Finger Heart", "id": "5827", "effect": "damage", "what": "Daño" },
    { "gift": "Doughnut", "effect": "spawn_goblin", "what": "Un goblin con tu nombre" }
  ],
  "giftsByDiamonds": [
    { "min": 1, "max": 9, "effect": "heal" },
    { "min": 10, "effect": "spawn_goblin" }
  ],
  "likes": { "every": 0, "effect": "heal" },
  "follow": { "effect": "heal" },
  "share": { "effect": "heal" },
  "chat": { "enabled": false, "prefix": "!", "cooldownSec": 30, "globalGapSec": 2, "commands": {} },
  "unmappedGifts": "ignore"
}
```

- `gift` es el nombre del regalo en TikTok y `id` su id numérico (más fiable). `also` añade otros nombres.
- `effect` debe existir en `effects.json`. Para varios efectos seguidos usa
  `"effects": [{ "effect": "heal" }, { "effect": "freeze", "delaySec": 2 }]` (máximo 8, esperas de hasta 30 s).
- `minCount` exige un combo mínimo (p. ej. 5 rosas seguidas) y `"each": true` repite el efecto por cada regalo
  del combo (hasta 100; los `singletonEffects` solo una vez).
- `params` cambia los parámetros de ese regalo: `{ "value": 32 }`, en la unidad del juego.
- `giftsByDiamonds` cubre los regalos sin regla, por su valor en diamantes; `unmappedGifts: "ignore"` ignora el resto.

## Comprobar un perfil

```bash
python3 tools/hiveshock.py check ruta/a/mi-juego
```

Comprueba los tres archivos y avisa de errores típicos: un regalo que apunta a un efecto que no existe, un label
sin efecto, un `_params` sobre un campo que no está, un rango vacío o puertos repetidos. Para una validación
estricta, cualquier validador de JSON Schema (draft 2020-12) sirve con los esquemas de [`schemas/`](schemas).
