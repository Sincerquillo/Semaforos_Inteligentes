# Historial, rendimiento y parámetros (Fase 7C)

Tres pantallas nuevas con las propuestas 7C-1 a 7C-3, aceptadas el 2026-12-06. Todas solo leen la base, salvo «Parámetros», y muestran la hora de Santo Domingo.

| Pantalla | Dónde | Quién la ve |
|---|---|---|
| Rendimiento | Menú «Rendimiento» | Administrador, operador y visualizador |
| Historial | Menú «Historial» | Administrador, operador y visualizador |
| Parámetros | Administración → «Parámetros» | Solo el administrador |

Con cinco opciones, el menú se pliega (botón ☰) en ventanas de menos de 1200 px.

## Rendimiento

Métricas descriptivas calculadas con los eventos guardados, sin estadística avanzada ni predicciones (sección 8.3).

- **Filtros, en una fila arriba de todo:**
  - **Periodo:** «Sesión» (desde que arrancó la aplicación) o «Un día» (en hora de Santo Domingo);
  - **Intersección:** A, B o las dos (7C-3).
- **Indicadores:**
  - activaciones de sensores: cada vez que un sensor empieza a detectar, **no vehículos exactos**;
  - turnos de verde: cada vez que una luz pasó a verde; en el corredor, Este y Oeste cuentan por separado;
  - espera media hasta el verde;
  - emergencias atendidas, con el tiempo medio hasta su verde.
- **Demanda por acceso:** mapa de calor de las activaciones de cada acceso. Un día tiene columnas de 1 hora; la sesión usa intervalos de 1, 5, 10, 15, 30 o 60 minutos, para que quepan 24 columnas como máximo. Más oscuro es más demanda (en el tema oscuro, más claro).
- **Cómo terminó cada verde (F0-10):** porcentaje de los verdes de cada intersección según el motivo:
  - sin más demanda;
  - llegó al máximo;
  - orden manual;
  - emergencia;
  - coordinación.
  
  Sale del campo `fin` de cada amarillo (sección 5.6), guardado en `EventosFase.MotivoFin`. Los verdes de un firmware anterior a la 6B, o de antes del script `03`, aparecen como «sin dato».
- **Espera media por acceso, A y B:** segundos desde que un acceso en rojo empieza a pedir paso hasta que recibe el verde.
  - Si los vehículos se van antes de recibir el verde, esa espera no cuenta.
  - Solo se miden las esperas que empiezan dentro del periodo.
- **Ver los datos en una tabla:** cada gráfica tiene su tabla, con todos los valores. Al pasar el mouse por una barra o una celda aparece su valor; las barras también se recorren con Tab.
- **Colores:** A en azul y B en magenta; el mapa de calor, en una sola tinta azul. Rojo, amarillo y verde quedan solo para las luces; el violeta, para la coordinación. Los colores se comprobaron con el validador de la guía de gráficas (contraste y diferencias para personas con daltonismo).
- En el celular, las gráficas se desplazan de lado dentro de su recuadro.

## Historial

Tabla con hora, intersección, tipo, evento, usuario y resultado, del más reciente al más antiguo (sección 8.3, pantalla 5).

- **Filtros:**
  - **tipo:** cambios de señal, acciones manuales, emergencias, coordinación, configuración o sesiones;
  - **intersección:** A, B o las dos;
  - **día:** en hora de Santo Domingo.
- **Qué muestra:**
  - Se muestran como máximo los **500 eventos más recientes** del día; para ver menos, elijan un tipo o una intersección.
  - La configuración y las sesiones no son de una intersección: aparecen solo con «A y B».
  - El corredor es de A y de B a la vez («A–B»).
- **Copiar como CSV** (como en el prototipo) copia la tabla al portapapeles; **Descargar CSV** guarda un archivo `historial-<día>-<intersección>.csv` en UTF-8, que Excel abre con las tildes bien. Si el navegador no deja usar el portapapeles, usen la descarga.

## Parámetros

Los 12 parámetros de la tabla `Parametros`, en **segundos**, con sus límites (7C-2).

| Grupo | Parámetros | Cómo se aplican |
|---|---|---|
| Tiempos del controlador | `VMIN`, `VMAX`, `EXT`, `AMA`, `DES`, `MAN` y `EMG` | Comando `T` enseguida a A y a B. Si A no está conectada, los recibe al reconectarse (PC-15). El controlador vuelve a validar cada valor |
| Coordinación A–B | `CORACT`, `CORMAX`, `SATUR` y `RETMAX` | El servidor los usa desde la próxima vuelta (250 ms), sin reiniciar. También usa `VMIN` y `EXT` |
| Desempate | `DESEMPATE` | Solo B, sin reiniciarla. A sigue con N, S, E, O: el firmware no tiene un comando para esto (PC-14) |

- Solo se guardan los valores que cambiaron. Un valor fuera de sus límites (por ejemplo, un amarillo de menos de 2 s), un verde mínimo mayor que el máximo o un desempate con letras repetidas no se guardan, y la página explica por qué.
- Primero se guarda (en `Parametros` y en `CambiosConfiguracion`, con el usuario y la hora) y después se aplica: si la base no responde, no se aplica nada.
- El resultado de cada cambio queda en el historial. Por ejemplo: «A: aplicado. B: aplicado.» o «A: sin conexión; los recibe al reconectarse.».

## Pruebas para cerrar la Fase 7C

Antes, ejecuten `database/scripts/03_Fase7.sql` ([database/README.md](../database/README.md)).

### En Visual Studio

1. **Compilar → Recompilar solución:** 0 errores y 0 advertencias. En el **Explorador de pruebas** deben pasar las **324**. Las de esta parte están en `ServicioRendimientoTests`, `GraficasTests`, `HistorialTests` y `ParametrosTests`.
2. Activen el emulador (en los *user secrets*, `Arduino:UsarEmulador` en `true`) y pulsen **F5**. Al terminar, vuelvan a ponerlo en `false`.

### En el navegador

1. **Permisos:**
   - el administrador, el operador y el visualizador ven «Rendimiento» e «Historial»;
   - el solicitante no las ve, y si escribe la dirección va a «Acceso denegado»;
   - «Parámetros» solo lo ve el administrador.
2. **Rendimiento:** dejen la aplicación funcionando unos 5 minutos con tráfico («Tráfico simulado», A y B, intensidad media).
   - Los cuatro indicadores tienen valores.
   - El mapa de calor tiene columnas de 1 minuto.
   - «Cómo terminó cada verde» muestra sobre todo «Sin más demanda».
   - Pidan una emergencia: al recargar, aparece «Emergencia» en ese gráfico y cuenta en «Emergencias atendidas».
   - Abran «Ver los datos en una tabla» y comparen con las barras.
3. **Un día:** elijan «Un día» y la fecha de hoy: los datos incluyen todo lo de hoy. Con un día sin datos, dice «No hay eventos guardados en este periodo».
4. **Historial:**
   - Filtren por «Acciones manuales» después de pedir un turno manual: aparece con su motivo y resultado.
   - Con «B» desaparecen los cambios de señal de A y la configuración.
   - «Descargar CSV» baja el archivo; ábranlo en Excel.
5. **Parámetros:**
   - Como administrador, cambien `EMG` a 12 s y guarden: el aviso dice «EMG = 12 s (A: aplicado. B: aplicado.)».
   - En el historial (tipo «Configuración») aparece el cambio, con «10 s → 12 s» y su nombre de usuario.
   - Prueben un amarillo de 1 s: no se guarda y la página explica el límite.
   - Al terminar, vuelvan `EMG` a 10 s.
6. **Tema y celular:** con el tema claro y el oscuro, y en el modo de dispositivo del navegador (F12, Ctrl+Shift+M), las tres pantallas se leen bien.

### Consultas para SQL Server Management Studio

```sql
-- Cómo terminaron los verdes de hoy (UTC), por intersección
SELECT i.Codigo, f.MotivoFin, COUNT(*) AS Verdes
FROM EventosFase AS f JOIN Intersecciones AS i ON i.Id = f.InterseccionId
WHERE f.Fase = 'Amarillo' AND f.FechaUtc >= CAST(SYSUTCDATETIME() AS date)
GROUP BY i.Codigo, f.MotivoFin
ORDER BY i.Codigo, Verdes DESC;

-- Últimos cambios de parámetros, con su responsable
SELECT TOP (10) c.FechaUtc, c.Elemento, c.ValorAnterior, c.ValorNuevo, c.Detalle, u.NombreUsuario
FROM CambiosConfiguracion AS c JOIN Usuarios AS u ON u.Id = c.UsuarioId
WHERE c.Categoria = 'Parametro'
ORDER BY c.FechaUtc DESC;
```
