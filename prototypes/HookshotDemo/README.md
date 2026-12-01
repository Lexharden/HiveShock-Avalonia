# HookshotDemo (prototipo)

Comprueba si HiveShock puede afectar a [Hookshot](https://github.com/NotRexed/Hookshot) (Ocarina of Time de
Switch 2 recompilado) **sin modificar Hookshot**: un proceso aparte habla el protocolo de HiveShock y escribe en
la memoria de `hookshot.exe` (como un trainer). Solo Windows. No forma parte del release ni de la solución.

## Prueba (15 min)

1. Compila y arranca: `dotnet run -c Release -- ` (opciones: `--help`). Escucha en `127.0.0.1:43000`.
2. Abre Hookshot y entra en una partida. Comprobación: `{"action":"ping"}` (ver abajo) debe decir
   «ventana de memoria presente».
3. Localiza el contador de rupias con **Cheat Engine** sobre `hookshot.exe`: busca el valor que ves en pantalla,
   gana o gasta rupias y repite hasta que quede una dirección. Cheat Engine da la dirección del proceso;
   si te la da relativa a la ventana del juego, también vale (se suma `0x100000000000`).
4. Reinicia con `--rupees 0xDIRECCION --rupees-size 2` (prueba 2 o 4 si no cambia).
5. Manda una acción a mano (PowerShell):

   ```powershell
   function Send($j){ $c=[Net.Sockets.TcpClient]::new('127.0.0.1',43000); $w=[IO.StreamWriter]::new($c.GetStream()); $w.WriteLine($j); $w.Flush(); $c.Close() }
   Send '{"action":"ping"}'
   Send '{"action":"peek","addr":"0xDIRECCION","size":2}'
   Send '{"action":"rupees","value":50}'
   ```

6. Si las rupias suben en pantalla, conecta HiveShock: copia `profile/hookshot-demo` a `config/profiles/` y
   elígelo; un regalo (Rosa) debe dar 10 rupias.

## Qué demuestra y qué no

- Si funciona: el puente HiveShock → juego es viable y el resto son offsets y funciones por localizar.
- Límites: solo valores en memoria (no hay spawn de enemigos ni llamadas a funciones del juego); la dirección
  puede cambiar entre ejecuciones o escenas (si es así, habrá que buscar un puntero estable); la UI puede no
  refrescarse hasta cambiar de pantalla; atado a la build `e0f3ccfa`.
- Si `OpenProcess` falla, ejecuta la consola como administrador.
