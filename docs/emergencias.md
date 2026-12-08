# Emergencias (Fase 7B)

Pantalla **Emergencias** del menú: solicitudes de prioridad para vehículos de emergencia en A y en B (sección 8.5 de la especificación). Las reglas son las propuestas 7B-1 a 7B-4, aceptadas el 2026-12-06.

## Quién hace qué

| Perfil | Ve la pantalla | Crea solicitudes | Rechaza (solo pendientes) | Cancela (pendientes o en verde) |
|---|:-:|:-:|:-:|:-:|
| Administrador | ✓ | ✓ | ✓ | ✓ todas |
| Operador | ✓ | — | ✓ | — |
| Solicitante de emergencia | ✓ | ✓ | — | ✓ solo las suyas |
| Visualizador | — | — | — | — |

El servidor comprueba cada acción. Una petición directa sin permiso responde **403**, y la de cancelar una solicitud ajena responde «Solo quien creó la solicitud… o un administrador pueden cancelarla».

## Cómo avanza una solicitud (7B-1)

1. **Recibida:** se guarda con el solicitante, el tipo de vehículo (ambulancia, bomberos o policía), la descripción, el acceso y la hora. Si no se puede guardar en la base, no se envía.
2. **Pendiente, en espera:** si la intersección ya atiende otra emergencia, espera su turno en el servidor, porque cada controlador atiende una a la vez.
3. **Pendiente, enviada al controlador:** el servidor envía `E,<acceso>` enseguida, sin esperar aprobación. El controlador termina el verde actual con amarillo y despeje: nunca pasa de rojo a verde de golpe.
4. **En verde:** cuando el acceso recibe el verde de emergencia, la lista la muestra «En verde» (en la base ya queda **Atendida**) y se anota la hora del verde (y cuántos segundos tardó).
5. **Atendida y cerrada:** al terminar ese verde (`EMG`, 10 s por defecto) se anota la hora de cierre.

La columna «Qué hizo el sistema» dice lo último que pasó. Por ejemplo: «Se envió E,N a A: Emergencia aceptada.», «Sin conexión con A: se enviará cuando vuelva.» o «Verde de emergencia de 10 s: de 14:16:40 a 14:16:50.».

- **Sin conexión con A:** queda pendiente y se reintenta cada 2 s; se envía al volver la conexión.
- **Si el controlador la pierde** (por ejemplo, el Arduino se reinició antes de darle el verde), el servidor la vuelve a enviar.
- **Si la aplicación se reinicia,** las solicitudes que quedaron abiertas se cierran solas como canceladas por el sistema: no se reenvían fuera de tiempo.
- Las horas se muestran en hora de Santo Domingo. La lista se actualiza sola cada 2 s.
- **Limitación:** el sistema no comprueba que el vehículo exista ni que la emergencia sea real.

## Rechazar y cancelar (7B-2 y 7B-3)

- **Rechazar** (administrador y operador): solo mientras está pendiente. Si ya se había enviado, el servidor envía `C` y el controlador la descarta. Una vez en verde ya no se rechaza; se cancela.
- **Cancelar** (quien la creó y el administrador): pendiente o en verde. Si estaba en verde, `C` hace que ese verde pase a amarillo enseguida.
- La solicitud guarda quién la cerró (`CerradaPorId`) y la hora de cierre.

## Escenario «Ambulancia» de B (7B-4)

En el panel «Tráfico simulado» del mapa, el administrador ve el escenario **Ambulancia (solo B)**. No cambia el tráfico: crea a su nombre una **solicitud real** en un acceso de B elegido al azar, que se sigue en «Emergencias». El operador no lo ve, y si envía la orden directamente recibe 403 (PC-04: el operador no crea emergencias).

## Relación con lo demás

- Una emergencia corta el corredor Este–Oeste enseguida, y mientras dura no se aceptan turnos manuales (reglas del controlador, sección 5.6).
- En el mapa, debajo de cada intersección, «Emergencia» muestra el acceso que el controlador tiene en emergencia.
- Rendimiento cuenta las emergencias atendidas y el tiempo medio hasta su verde. El historial muestra cada solicitud con su estado.

## Pruebas para cerrar la Fase 7B

Antes, ejecuten `database/scripts/03_Fase7.sql` ([database/README.md](../database/README.md)).

### En Visual Studio

1. **Compilar → Recompilar solución:** 0 errores y 0 advertencias. En el **Explorador de pruebas** deben pasar las **324**. Las de esta parte están en `ServicioEmergenciasTests` y `EmergenciasTests`.
2. Activen el emulador (en los *user secrets*, `Arduino:UsarEmulador` en `true`) y pulsen **F5**. Al terminar, vuelvan a ponerlo en `false`.

### En el navegador

1. **Permisos:** entren con cada perfil.
   - El administrador, el operador y el solicitante ven «Emergencias» en el menú; el visualizador no, y si escribe `/Emergencias` va a «Acceso denegado».
   - El formulario lo ven solo el administrador y el solicitante.
2. **Solicitud en B (P-09):** como solicitante, pidan **B · Este · Ambulancia** con una descripción.
   - La lista la muestra «Pendiente».
   - En 1 o 2 s pasa a «En verde», con la hora del verde.
   - Unos 10 s después aparece en «Terminadas» como «Atendida», con la hora de cierre.
   - En el mapa, si B tenía otro acceso en verde, ese verde pasa por amarillo y despeje antes del verde de Este.
3. **Una a la vez:** pidan dos seguidas en B (Norte y Sur). La segunda dice «En espera: B atiende primero la solicitud #…» y se envía cuando termina la primera.
4. **Rechazar:** como solicitante, pidan una en A. Como operador, recházenla mientras está pendiente. Queda «Rechazada, por operador». En una que ya está en verde, el botón «Rechazar» no aparece.
5. **Cancelar:** como solicitante, pidan una y cancélenla durante su verde: en el mapa, ese verde pasa a amarillo enseguida. Comprueben que el solicitante no tiene el botón «Cancelar» en las solicitudes de otros.
6. **Ambulancia:** como administrador, en «Tráfico simulado» elijan **B · Ambulancia** y apliquen. El aviso dice «Escenario «Ambulancia»: Solicitud #… registrada para … de B». Como operador, el escenario no aparece.
7. **Con el Arduino** (opcional, solo el cable USB, emulador en `false`): una solicitud en A queda «enviada al controlador» y pasa a «En verde» igual que con el emulador. Mientras los LED no estén conectados, el verde se ve en el mapa (los semáforos de A), no en la maqueta.

### Consultas para SQL Server Management Studio

```sql
SELECT TOP (20) s.Id, i.Codigo AS Interseccion, a.Orientacion, s.TipoVehiculo, s.Estado,
       s.FechaRecepcionUtc, s.FechaVerdeUtc, s.FechaCierreUtc, s.AccionEjecutada,
       u.NombreUsuario AS Solicitante, c.NombreUsuario AS CerradaPor, s.Origen
FROM SolicitudesEmergencia AS s
JOIN Accesos AS a ON a.Id = s.AccesoId
JOIN Intersecciones AS i ON i.Id = a.InterseccionId
JOIN Usuarios AS u ON u.Id = s.SolicitanteId
LEFT JOIN Usuarios AS c ON c.Id = s.CerradaPorId
ORDER BY s.Id DESC;
```

Las horas están en UTC (4 horas más que en Santo Domingo).

## Problemas comunes

| Problema | Causa probable | Qué hacer |
|---|---|---|
| «No se pudo registrar la solicitud en la base de datos» | La base no responde o falta un script | Revisen el panel «Sistema» del mapa |
| La solicitud de A queda «Sin conexión con A» | El Arduino no está conectado o el puerto lo usa otro programa | Conecten el Arduino o cierren el Monitor Serie; se envía sola al volver |
| Una solicitud quedó «Cancelada por el sistema» | La aplicación se reinició antes de atenderla | Es lo esperado: si la emergencia sigue, pidan otra |
