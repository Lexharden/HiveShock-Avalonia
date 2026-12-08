# 10. Publicar tu integración

## Qué incluir

```
MiJuego-HiveShock-1.0.0.zip
├── LEEME.txt                      cómo instalar y activar (en pocas líneas)
├── mod/  o  el port compilado     tu mod (.dll, carpeta de UE4SS…) o tu port
└── perfil/
    └── mi-juego/
        ├── profile.json
        ├── effects.json
        └── gifts.json
```

**No incluyas nunca:** ROMs, ISOs, ejecutables o archivos del juego original, ni assets extraídos. Cada jugador pone
los suyos. Tampoco incluyas la app HiveShock: enlaza a la página oficial de descargas
([github.com/Lexharden/HiveShock/releases](https://github.com/Lexharden/HiveShock/releases)).

## El LEEME

Un streamer lo leerá en dos minutos antes de un directo. Que diga:

1. **Requisitos:** versión del juego o del port, cargador de mods y su versión, versión mínima de HiveShock.
2. **Instalar el mod:** dónde se copia cada cosa.
3. **Instalar el perfil:** copiar `perfil/mi-juego/` a la carpeta de perfiles
   (Windows: `%LOCALAPPDATA%\HiveShock\profiles\`; macOS: `~/Library/Application Support/HiveShock/profiles/`;
   Linux: `~/.local/share/HiveShock/profiles/`) y reiniciar HiveShock.
4. **Activarlo en el juego:** el menú y la opción.
5. **Probar:** en HiveShock, elegir el juego, modo Pruebas, **Probar sin conexión** y lanzar un efecto.
6. **Si usas el puente por archivo:** la orden de `hiveshock.py relay` exacta, con las rutas que espera tu mod.

## Versiones

- Pon versión al mod y al perfil, y súbela con cada cambio.
- **No cambies los ids de los efectos** entre versiones: las reglas de regalos del streamer apuntan a ellos. Si un
  efecto desaparece, deja el id funcionando (aunque haga algo parecido) o avisa claramente en el cambio de versión.
- Anota los cambios (un `CHANGELOG`) para que el streamer sepa qué hay nuevo.

## Licencias

- El SDK (`sdk/`) es MIT: puedes copiar los receptores en tu mod o port, también en proyectos comerciales. Mantén el
  aviso de licencia del archivo.
- Respeta la licencia del port o del cargador sobre el que trabajas (muchos ports son GPL o similares: tu
  modificación tendría que publicarse con su código).
- La app HiveShock es gratuita pero no es de código abierto: no redistribuyas sus archivos.

## Dónde publicarlo

- En tu repositorio de GitHub, en Nexus Mods, Thunderstore o la página de mods del juego.
- Cuéntalo en el [Discord de HiveShock](https://discord.gg/QTdQffuZF3): si funciona bien, puede aparecer en la lista de
  juegos de [hive.yafel.dev](https://hive.yafel.dev/hiveshock/) y, si el autor está de acuerdo, el perfil puede entrar en
  el catálogo oficial que trae la app.

## Antes de publicar

- [ ] `python3 tools/hiveshock.py check` sin errores ni avisos.
- [ ] Todas las pruebas de [Probar y solucionar problemas](09-probar-y-solucionar.md#orden-recomendado-de-pruebas).
- [ ] HiveShock está **apagado por defecto** en el juego, y los efectos peligrosos también.
- [ ] El juego funciona igual con HiveShock cerrado.
- [ ] El LEEME explica la instalación en menos de una pantalla.
- [ ] No hay archivos del juego original en el paquete.
