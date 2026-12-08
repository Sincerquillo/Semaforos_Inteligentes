# Simulador de la lógica del firmware

Herramienta de verificación. **No es parte de la aplicación** ni de la solución de Visual Studio.

## Qué contiene

- `Firmware.cs`: copia en C#, línea por línea, de la lógica de `Semaforos_Inteligentes/Semaforos_Inteligentes.ino` (Fase 6B: incluye el comando `X`, el corredor Este–Oeste, las retenciones y el campo `fin`). Usa un reloj simulado en lugar de `millis()` y sensores simulados en lugar de los pines.
- `Program.cs`: 26 escenarios de prueba.
  - Del paso 1B (20): P-01 a P-05, fila, turno manual, emergencia, cancelación, comando `T` y comandos mal escritos.
  - De la Fase 6B (6): el corredor corta el verde de Norte al cumplir el mínimo, Este y Oeste juntos, corredor solo con los accesos que tienen vehículos, fin sin detección, la emergencia corta el corredor, el verde de Este se convierte en corredor sin cortarse, retención y formato del comando `X` con su vencimiento a los 3 s.
- En cada milisegundo revisa las reglas de seguridad:
  - nunca dos verdes, salvo Este y Oeste durante el verde del corredor, con Norte y Sur en rojo;
  - nunca verde y amarillo a la vez, ni de verde a rojo;
  - amarillo y despeje completos;
  - ningún verde normal, manual o del corredor sin demanda, y ningún verde normal para un acceso retenido;
  - todo amarillo trae un `fin` válido y las demás fases no lo traen;
  - todo `estado` trae `corr` y `ret`, y todos los mensajes son JSON válido.

## Para qué sirve

- Se usó para comprobar el firmware antes de probarlo en la maqueta, porque en la computadora no hay un compilador de C++ que pueda ejecutar el `.ino`.
- En la Fase 4, sus escenarios sirven de base para las pruebas del motor de intersección en C#, que debe seguir las mismas reglas.

## Cómo ejecutarlo

Desde la carpeta raíz del proyecto:

```powershell
dotnet run --project docs/referencias/simulador-firmware
```

Debe terminar con «Los 26 escenarios pasaron.». La advertencia CS0162 («Unreachable code detected») es normal: viene de `SENSOR_ACTIVO_EN_BAJO`, que es una constante. Las carpetas `bin/` y `obj/` que se crean al ejecutarlo se pueden borrar; Git ya las ignora.

## Importante

Si se cambia la lógica del `.ino`, hay que hacer el mismo cambio en `Firmware.cs`. Si no, el simulador deja de representar al firmware.

Estos escenarios prueban la lógica, no la maqueta: el cableado, los sensores y los LED se prueban aparte, con la guía `docs/guia-pines-y-cableado.md`.
