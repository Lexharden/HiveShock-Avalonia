# 9. Probar y solucionar problemas

## Las herramientas

| Quieres… | Usa |
| --- | --- |
| Ver qué manda HiveShock, **sin el juego** | `python3 tools/hiveshock.py game` (hace de juego e imprime cada efecto) |
| Lanzar un efecto, **sin directo** | HiveShock en modo **Pruebas** → **Probar sin conexión**, y `python3 tools/hiveshock.py fire heal --user Ana` (o **Probar en el juego** en la página Regalos) |
| Mandar un evento como si fuera el juego, **sin el juego** | `python3 tools/hiveshock.py event player_death` |
| Revisar un perfil | `python3 tools/hiveshock.py check ruta/al/perfil` |
| Puente por archivo (Lua sin sockets) | `python3 tools/hiveshock.py relay --out efectos.jsonl --events eventos.jsonl` |
| Ver qué hace HiveShock | La actividad de la app y el registro (Diagnóstico) |

## Orden recomendado de pruebas

1. **Perfil:** `check` sin errores.
2. **Comunicación:** el juego abierto, HiveShock en modo Pruebas, `fire` de un efecto. El juego debe registrarlo (log o
   pantalla).
3. **Cada efecto una vez**, en partida normal, con y sin nombre (`--user`). Prueba un nombre raro:
   `--user "José 🐝 ñ"`.
4. **Fuera de partida:** lanza efectos en la pantalla de título, el menú de pausa, una cinemática y una carga. Deben
   **esperar** y aplicarse al volver al juego, sin crashear.
5. **Volumen:** 50 efectos seguidos. En PowerShell:
   `1..50 | % { python tools/hiveshock.py fire damage }`. En macOS/Linux:
   `for i in $(seq 50); do python3 tools/hiveshock.py fire damage; done`.
6. **Duraciones:** un efecto temporal, otro igual encima, y salir de la partida mientras está activo.
7. **Enemigos:** muchos a la vez, en salas pequeñas, al cambiar de sala.
8. **Muerte:** morir debe sumar 1 al contador de HiveShock (una sola vez).
9. **HiveShock cerrado:** el juego debe funcionar igual, sin congelarse ni llenar el log de errores.
10. **Cerrar y abrir el juego** con efectos en cola: no debe crashear al salir.
11. **Un directo de prueba** corto, con amigos mandando regalos baratos, antes del directo de verdad.

## Problemas frecuentes

### El juego no recibe nada

| Comprueba | Cómo |
| --- | --- |
| HiveShock está **conectado** (modo Pruebas o en vivo) | En la app, el botón debe decir que está conectado |
| El juego activo en HiveShock es **el tuyo** | Inicio → Juego |
| El juego **escucha** en el 43000 | `python3 tools/hiveshock.py game` con el juego **cerrado** funciona → el puerto está libre. Con el juego abierto, Windows: `netstat -ano \| findstr 43000`; macOS/Linux: `lsof -i :43000` |
| HiveShock **espera** al juego | En la actividad sale «Juego no disponible… reintentando»: el juego no está escuchando (interruptor apagado, otro puerto, el receptor no arrancó) |
| Puertos iguales | `gamePort` del perfil = puerto del juego |
| **Otro juego o puente** ya usa el 43000 | Cierra el otro juego con HiveShock (por ejemplo, Ship of Harkinian y 2Ship a la vez) |

### Llega el efecto pero no pasa nada

- El `action` de `effects.json` no coincide con el que mira el código (mayúsculas, guiones bajos). Escribe en el log
  el `action` recibido.
- El juego cree que el jugador no puede recibir efectos (siempre en cola). Escribe en el log por qué espera.
- El valor está fuera del rango que valida tu código.

### El juego se congela o crashea

- **Al llegar un efecto:** lo aplicas desde el hilo de red. Muévelo al bucle del juego.
- **Con HiveShock cerrado:** algo espera la red en el hilo del juego (por ejemplo, conectar al 43002 sin hilo
  aparte). Usa `send_event` / `SendEvent` de los receptores del SDK, que nunca bloquean.
- **En menús o cargas:** falta comprobar que hay partida y jugador antes de aplicar.
- **Al cerrar el juego:** para el receptor (`stop()` / `Dispose()`) antes de que se destruya el resto.

### Los nombres salen con cuadros o «?»

La fuente del juego no tiene esas letras o emojis. Sustituye los caracteres que la fuente no tenga antes de dibujar
el nombre (los receptores ya te dan el texto en UTF-8 correcto).

### Los eventos no llegan (contador de muertes)

- HiveShock debe estar **conectado** y en el **mismo PC** que el juego (los eventos solo se aceptan en local).
- `supportsDeathEvents` debe ser `true` en `profile.json`.
- La línea debe tener `"event":"player_death"` y terminar en salto de línea.

### Mods de Unity / Unreal

| Síntoma | Solución |
| --- | --- |
| BepInEx no crea `LogOutput.log` | Arquitectura equivocada (x86/x64), o en Linux/Steam Deck falta `WINEDLLOVERRIDES="winhttp=n,b" %command%` |
| El plugin carga pero `Update()` nunca se ejecuta | Algunos juegos destruyen el objeto de BepInEx: en `BepInEx.cfg`, `[Chainloader] HideManagerGameObject = true` |
| `TypeLoadException` / no encuentra una clase | Compilaste contra otra versión del juego o del framework (`-T`); recompila con las referencias del juego instalado |
| UE4SS no carga el mod | No está en `mods.txt` o falta `enabled.txt`; mira `UE4SS.log` |
| El antivirus borra el cargador | Los cargadores se inyectan en el juego y algunos antivirus los marcan: añade una excepción para la carpeta del juego |

### Firewall

Solo afecta si HiveShock y el juego están en **equipos distintos** (opción «Allow LAN»): permite al juego aceptar
conexiones en el puerto 43000 en la red privada. En el mismo PC no hace falta.

## Pedir ayuda

En el [Discord](https://discord.gg/QTdQffuZF3), incluye: juego y versión, tipo de integración (port, mod, recomp), qué
hiciste, qué esperabas, qué pasó, el log del juego y el registro de HiveShock en ese momento, y el resultado de
`hiveshock.py check` sobre tu perfil.
