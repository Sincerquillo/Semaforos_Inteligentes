# Base de datos — cómo ejecutar los scripts

La base de datos del proyecto es **SQL Server**. Claude Code genera los scripts y ustedes los ejecutan a mano en su servidor, por ejemplo con **SQL Server Management Studio (SSMS)**. El modelo de datos (tablas, relaciones y decisiones) está explicado en [docs/modelo-de-datos.md](../docs/modelo-de-datos.md).

## Qué hay en esta carpeta

| Archivo | Qué hace | Dónde se ejecuta |
|---|---|---|
| `scripts/00_crear_base_de_datos.sql` | Crea la base vacía `SemaforosInteligentes`, si no existe. Es opcional: sáltenlo si ya tienen la base | En `master` |
| `scripts/01_Inicial.sql` | Crea las 13 tablas y carga los datos de referencia: intersecciones A y B, 8 accesos, 24 sensores y 8 parámetros | En la base del proyecto |
| `scripts/02_Fase6.sql` | Fase 6: acepta el turno `Corredor` y la categoría `Simulacion`, y agrega 4 parámetros de la coordinación (`CORACT`, `CORMAX`, `SATUR` y `RETMAX`). No borra ni cambia datos | En la base del proyecto, después del `01` |
| `scripts/03_Fase7.sql` | Fases 6B y 7: agrega la columna `MotivoFin` a `EventosFase` (por qué terminó cada verde), que puede quedar vacía, con su restricción. No borra ni cambia datos | En la base del proyecto, después del `02` |
| `generar-scripts.ps1` | Vuelve a generar los scripts a partir de las migraciones. Lo usa quien mantiene el modelo (ver el final de este archivo) | No se ejecuta en SQL Server |

Todos los scripts numerados desde el `01` son **idempotentes**: si se ejecutan dos veces, la segunda no cambia nada. Cada uno empieza con una protección: si por error están en `master` (u otra base del sistema), el script se detiene sin cambiar nada y muestra un aviso.

## Paso a paso

Necesitan una cuenta con permiso para crear tablas en la base (por ejemplo, `db_owner`).

### 1. Crear la base (opcional)

1. Abran SSMS y conéctense a su servidor.
2. Menú **Archivo → Abrir → Archivo…** y elijan `database/scripts/00_crear_base_de_datos.sql`.
3. Pulsen **Ejecutar** (o F5). Deben ver «Base de datos SemaforosInteligentes creada.» o «…ya existía: no se hizo nada.».

Si quieren otro nombre para la base, cámbienlo en ese archivo y en la cadena de conexión del paso 4.

### 2. Crear las tablas

1. Abran `database/scripts/01_Inicial.sql`.
2. En la lista desplegable de bases de datos de la barra de herramientas (arriba a la izquierda), elijan **SemaforosInteligentes**. Es el paso más importante: si queda `master`, el script se detiene con el aviso «Están en la base de sistema…».
3. Pulsen **Ejecutar**. Debe terminar con «Los comandos se completaron correctamente».

### 3. Comprobar

En una consulta nueva sobre la base del proyecto:

```sql
SELECT * FROM Intersecciones;               -- 2 filas: A (Fisica) y B (Virtual)
SELECT COUNT(*) AS Accesos FROM Accesos;    -- 8
SELECT COUNT(*) AS Sensores FROM Sensores;  -- 24
SELECT * FROM Parametros;                   -- 8 filas: VMIN, VMAX, EXT, AMA, DES, MAN, EMG y DESEMPATE
SELECT * FROM __EFMigrationsHistory;        -- 1 fila: ..._Inicial
```

### 4. Decirle a la aplicación dónde está la base

La cadena de conexión real **no va en el repositorio**: va en los *user secrets* de Visual Studio, que se guardan fuera de la carpeta del proyecto (en el perfil de Windows de cada persona). Cada computadora que ejecute la aplicación necesita los suyos.

1. En Visual Studio, en el Explorador de soluciones, hagan clic derecho en el proyecto `Semaforos_Inteligentes.Web` → **Administrar secretos de usuario**.
2. Se abre el archivo `secrets.json`. Escriban esto, cambiando `<servidor>`:

   ```json
   {
     "ConnectionStrings": {
       "SemaforosInteligentes": "Server=<servidor>;Database=SemaforosInteligentes;Trusted_Connection=True;TrustServerCertificate=True"
     }
   }
   ```

   - `<servidor>` puede ser `localhost` (SQL Server en la misma computadora), `localhost\SQLEXPRESS` (si usan SQL Server Express) o el nombre o la IP de otra computadora.
   - Si entran con un usuario de SQL Server en lugar de su cuenta de Windows, cambien `Trusted_Connection=True` por `User Id=<usuario>;Password=<contraseña>`. La contraseña queda solo en ese archivo de su computadora.
   - `TrustServerCertificate=True` sirve para servidores de desarrollo con certificado propio. No lo usen en una instalación definitiva.
3. Guarden el archivo.

En `appsettings.json` hay una cadena de ejemplo con el servidor `NOMBRE_DEL_SERVIDOR`, que no existe: si la aplicación la usa, es porque falta este paso.

### 5. Probar la conexión

Pulsen **F5** en Visual Studio. La tarjeta **Base de datos** de la página inicial debe decir **«Conectada y al día»**, con 2 intersecciones, 8 accesos, 24 sensores y 8 parámetros. Si dice «Conectada, pero faltan scripts por ejecutar», muestra cuáles faltan.

## Cuando aparezcan scripts nuevos

Cuando el modelo cambie, se agregará un script con el número siguiente (`02_…`, `03_…`). Ejecuten **en orden** los que todavía no hayan ejecutado; la página inicial les dice cuáles faltan. Como son idempotentes, ejecutar uno de más no causa problemas. No editen los scripts a mano.

**Script `02_Fase6.sql` (2026-12-06).** Se ejecuta igual que el `01`: ábranlo, elijan la base del proyecto y pulsen **Ejecutar**. Después:

```sql
SELECT * FROM Parametros;              -- 12 filas: las 8 de antes más CORACT, CORMAX, SATUR y RETMAX
SELECT * FROM __EFMigrationsHistory;   -- 2 filas: ..._Inicial y ..._Fase6
```

La tarjeta «Base de datos» debe volver a decir «Conectada y al día», ahora con 12 parámetros. Más detalles en [docs/interseccion-b-y-coordinacion.md](../docs/interseccion-b-y-coordinacion.md).

**Script `03_Fase7.sql` (2026-12-06).** Ejecútenlo **antes de usar esta versión de la aplicación**: mientras falte, la base no tiene la columna `MotivoFin` y no acepta los eventos de fase, así que el escritor de eventos descarta esos lotes (la aplicación sigue funcionando y el panel «Sistema» del mapa avisa que falta el `03_Fase7.sql`). Se ejecuta igual que los anteriores. Después:

```sql
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'EventosFase' AND COLUMN_NAME = 'MotivoFin';   -- 1 fila: nvarchar, YES
SELECT * FROM __EFMigrationsHistory;                              -- 3 filas: ..._Inicial, ..._Fase6 y ..._Fase7
```

Con la aplicación funcionando, cada amarillo nuevo guarda su motivo:

```sql
SELECT TOP (20) f.FechaUtc, i.Codigo, f.Turno, f.MotivoFin
FROM EventosFase AS f JOIN Intersecciones AS i ON i.Id = f.InterseccionId
WHERE f.Fase = 'Amarillo'
ORDER BY f.FechaUtc DESC;   -- MotivoFin: SinDemanda, Maximo, Manual, Emergencia o Coordinacion
```

Las filas de antes del `03` quedan con `MotivoFin` vacío (NULL): Rendimiento las muestra como «sin dato». Con el Arduino real, los amarillos traen motivo cuando la placa tiene el firmware de la Fase 6B. Las pantallas nuevas están explicadas en [docs/emergencias.md](../docs/emergencias.md) y [docs/historial-rendimiento-y-parametros.md](../docs/historial-rendimiento-y-parametros.md).

## Para quien mantiene el modelo (Claude Code)

- **No** usar `Update-Database` ni `dotnet ef database update` contra el servidor del equipo. Además, la fábrica de migraciones apunta a un servidor ficticio, así que esos comandos no llegan a ninguna base.
- Después de cambiar las entidades o sus configuraciones:

  ```powershell
  dotnet tool restore
  dotnet ef migrations add <NombreDelCambio> --project src/Semaforos_Inteligentes.Web --output-dir Data/Migraciones
  powershell -ExecutionPolicy Bypass -File database/generar-scripts.ps1
  ```

- Las pruebas `NoHayCambiosDelModeloSinMigracion` y `LosScriptsSqlEstanAlDia` fallan si se olvida alguno de esos pasos.
