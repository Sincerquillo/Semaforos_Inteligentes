# Conexión de la aplicación con el Arduino (y con el emulador)

La aplicación web se comunica con la intersección A por el cable USB, a 115200 baudios, con el protocolo de las secciones 5.5 y 5.6 de la especificación. Si no hay maqueta, puede usar un **emulador** que sigue las mismas reglas que el firmware.

## Qué hace la aplicación con la conexión

- Al arrancar, abre el puerto del Arduino (o el emulador) y no lo suelta mientras está encendida.
- Al abrir el puerto, **el Mega se reinicia**: hace la prueba de luces y después envía `inicio`. La aplicación espera ese mensaje antes de enviar comandos.
- Después de cada reinicio, le reenvía al Arduino los tiempos guardados en la base de datos (`T,VMIN,6000`, etc.) y los comprueba con `K` (PC-15).
- Cada segundo recibe el estado completo y lo guarda **en memoria**: eso es lo que muestra el gemelo digital. En la base de datos guarda solo los **cambios** de luz, de sensor y de fase, marcados como `Real` o `Emulado`.
- Si se desconecta el USB, o el Arduino deja de enviar datos durante 10 segundos, marca **«Sin conexión»**, deja de mostrar luces y vuelve a intentar cada 3 segundos.

> **Un programa a la vez.** Mientras la aplicación está encendida, el puerto está ocupado:
> - cierren el **Monitor Serie** del Arduino IDE antes de pulsar F5;
> - para **subir firmware**, primero detengan la aplicación (Shift+F5 en Visual Studio).

## Configurar el puerto (cada computadora)

El número de puerto cambia de una computadora a otra, así que cada una lo pone en sus *user secrets* (PC-19):

1. Conecten el Mega por USB y busquen su puerto en el Arduino IDE (**Herramientas → Puerto**) o en el Administrador de dispositivos de Windows (**Puertos (COM y LPT)**). En la computadora donde se revisó el proyecto, `COM3` **no** es el Arduino.
2. En Visual Studio, clic derecho en `Semaforos_Inteligentes.Web` → **Administrar secretos de usuario**.
3. Agreguen la sección `Arduino` junto a la cadena de conexión:

   ```json
   {
     "ConnectionStrings": {
       "SemaforosInteligentes": "Server=<servidor>;Database=SemaforosInteligentes;Trusted_Connection=True;TrustServerCertificate=True"
     },
     "Arduino": {
       "Puerto": "COM4"
     }
   }
   ```

4. Guarden y reinicien la aplicación (Shift+F5 y luego F5).

## Usar el emulador (sin maqueta)

El emulador reemplaza al Arduino para desarrollar y hacer demostraciones (PC-16). Usa el mismo motor de reglas y genera tráfico al azar: los vehículos llegan, esperan en rojo y cruzan en verde.

- Para activarlo, en los *user secrets*: `"Arduino": { "UsarEmulador": true }`. Para volver al Arduino, cámbienlo a `false`.
- Mientras está activo, **todas las páginas muestran arriba el aviso «Modo emulador»** y los datos se guardan como `Emulado`. Nunca se mezclan con los datos reales.
- La cantidad de tráfico se ajusta con `"EmuladorLlegadasPorMinuto"` (por defecto, 4 vehículos por minuto en cada acceso).

## Dónde ver el estado

- **Mapa en vivo** (página inicial, desde la Fase 7): el dibujo de A muestra las luces y los sensores, y debajo están la conexión, la fase y la fila. Sin datos actualizados, los semáforos se dibujan vacíos. Guía: [mapa-en-vivo.md](mapa-en-vivo.md).
- **JSON:** `/api/estado/a` (por ejemplo, `http://localhost:5133/api/estado/a`). Desde la Fase 6 también están `/api/estado/b` (la intersección B) y `/api/estado` (A, B y la coordinación juntas), que es lo que consultará el gemelo digital cada segundo. Desde la Fase 5 **exigen haber iniciado sesión** (con cualquier perfil): ábranlos en el mismo navegador donde entraron; sin sesión responden 401 ([usuarios-y-permisos.md](usuarios-y-permisos.md)). Campos principales:

| Campo | Significado |
|---|---|
| `conexion` | `Iniciando`, `PuertoSinConfigurar`, `Conectando`, `Conectado` o `SinConexion` |
| `origen` | `Real` (Arduino) o `Emulado` |
| `datosActualizados` | `true` solo si el último mensaje llegó hace menos de 3 segundos |
| `controlador` | Fase, acceso activo, turno, luces y sensores de cada acceso, fila, emergencia y turno manual. Es `null` si no hay datos actualizados: **nunca se muestran luces que podrían no ser reales** |
| `controlador.coordinacion` | Corredor y accesos retenidos que informa el controlador (Fase 6). Con un firmware anterior a la Fase 6B es `null`: esa placa no tiene el comando de coordinación. Con el firmware de la Fase 6B trae `corredor` y `retenidos`. Ver [interseccion-b-y-coordinacion.md](interseccion-b-y-coordinacion.md) |
| `parametros` | Si los tiempos se reenviaron bien (`Sincronizados`) y los que informó el Arduino con `K` |
| `detalle` | Explicación en palabras; útil cuando algo falla |

## Ver los eventos en la base de datos

En SQL Server Management Studio, sobre la base del proyecto:

```sql
SELECT TOP 20 * FROM CambiosSemaforo ORDER BY Id DESC;
SELECT TOP 20 * FROM EventosSensor   ORDER BY Id DESC;
SELECT TOP 20 * FROM EventosFase     ORDER BY Id DESC;
```

La columna `Origen` dice `Real` o `Emulado`. Las fechas están en UTC: Santo Domingo es UTC−4.

## Pruebas para cerrar la Fase 4

Necesitan la base de datos de la Fase 3 funcionando (panel «Sistema» del mapa: «Base de datos: Conectada y al día»).

**Con el emulador:**
1. Activen el emulador y pulsen F5. Debe aparecer el aviso «Modo emulador»; en el mapa, A debe decir «Emulador de la maqueta» y «Conexión: Conectado».
2. Abran `/api/estado/a` y recárguenlo varias veces: las luces y los sensores deben cambiar, y `parametros.sincronizacion` debe decir `Sincronizados`.
3. Ejecuten las consultas de arriba: debe haber filas con `Origen = 'Emulado'`.

**Con el Arduino** (los pasos 1, 2, 4 y 5 se pueden hacer solo con la placa por USB; el 3 necesita las luces y los sensores conectados):
1. Cierren el Monitor Serie, desactiven el emulador, configuren el puerto y pulsen F5.
2. La placa se reinicia (con las luces conectadas se ve la prueba de luces). En unos 6 segundos, A debe decir «Maqueta (Arduino)» y «Conexión: Conectado».
3. Muevan carritos y recarguen `/api/estado/a`: los sensores y las luces deben coincidir con la maqueta.
4. Ejecuten las consultas: debe haber filas con `Origen = 'Real'`. Sin sensores ni tráfico, el Arduino se queda en reposo (todo en rojo), así que habrá muy pocas filas; por ejemplo, en `EventosFase`, el paso a reposo después de cada arranque.
5. Desconecten el USB: en unos segundos A dice «Sin conexión», sus semáforos se dibujan vacíos y el JSON deja de mostrar luces. Vuelvan a conectarlo: la aplicación se reconecta sola.

## Depurar con el Arduino conectado (Visual Studio)

- **`TimeoutException` en `ConexionSerie`.** Mientras el Mega se reinicia y hace la prueba de luces, pasa más de 5 s sin enviar una línea completa, y `ReadLine` lanza `TimeoutException`. Es normal, y el código lo atrapa y vuelve a leer.
  - Antes, la excepción se atrapaba fuera de `Task.Run`, y Visual Studio («Solo mi código») la mostraba como «no controlada por el código de usuario» y se detenía.
  - Desde el 2026-12-05 se atrapa **dentro** de la tarea, así que el depurador ya no debería detenerse.
  - Si aun así se detiene, en la ventana de la excepción desmarquen «Interrumpir cuando este tipo de excepción no esté controlado por el código de usuario» para `System.TimeoutException`. Es solo una opción del depurador; no cambia el programa.
- **Detenerse en un punto de interrupción** mientras la aplicación está conectada tiene un efecto: el reloj sigue corriendo. Si la pausa dura más de 10 s, al continuar el servicio cree que el Arduino dejó de hablar y reconecta, lo que reinicia la placa (DTR). Es lo esperado; la conexión se recupera sola en unos segundos.

## Problemas comunes

| Lo que dice la aplicación | Causa | Qué hacer |
|---|---|---|
| «Puerto sin configurar» | No hay `Arduino:Puerto` en los *user secrets* | Sección «Configurar el puerto» |
| «el puerto está ocupado por otro programa» | El Monitor Serie (u otro programa) tiene el puerto abierto | Ciérrenlo; la aplicación reintenta sola |
| «ese puerto no existe» | Número de puerto equivocado o Arduino desconectado | Revisen el cable y el número |
| «El controlador no envió datos durante 10 segundos» | La placa no tiene el firmware, está colgada o la velocidad no coincide | Suban el firmware y revisen que sea 115200 baudios |
| `parametros.sincronizacion` = `SinBaseDeDatos` | No se pudieron leer los tiempos guardados | Revisen la base de datos (Fase 3). El Arduino sigue con sus valores por defecto |
| `parametros.sincronizacion` = `Diferentes` | El Arduino rechazó algún tiempo guardado | Revisen la tabla `Parametros` (límites en la sección 5.6) |
| La subida del firmware falla con «puerto ocupado» | La aplicación tiene el puerto abierto | Detengan la aplicación (Shift+F5) y vuelvan a subir |
