# Modelo de datos

Base de datos SQL Server, creada con Entity Framework Core 10 a partir de las clases de `src/Semaforos_Inteligentes.Web/Entities`. Las reglas de cada tabla (largos, índices, restricciones y datos de referencia) están en `src/Semaforos_Inteligentes.Web/Data/Configuraciones`. Cómo ejecutar los scripts: [database/README.md](../database/README.md).

## Diagrama entidad-relación

`PK` = clave primaria, `FK` = clave foránea, `UK` = valor único. Las líneas con `o` del lado de una tabla indican que la relación es opcional (la columna admite nulos).

```mermaid
erDiagram
    Intersecciones ||--|{ Accesos : "tiene 4"
    Accesos ||--|{ Sensores : "tiene 3"
    Accesos ||--o{ CambiosSemaforo : "cambia de color"
    Sensores ||--o{ EventosSensor : "detecta"
    Intersecciones ||--o{ EventosFase : "cambia de fase"
    Accesos |o--o{ EventosFase : "acceso activo"
    Accesos |o--o{ EventosCoordinacion : "retenido"
    Usuarios ||--o{ AccionesManuales : "pide"
    Accesos ||--o{ AccionesManuales : "para"
    Usuarios ||--o{ SolicitudesEmergencia : "solicita"
    Usuarios |o--o{ SolicitudesEmergencia : "cierra"
    Accesos ||--o{ SolicitudesEmergencia : "para"
    Usuarios |o--o{ Parametros : "modifica"
    Usuarios ||--o{ CambiosConfiguracion : "responsable"
    Usuarios ||--o{ EventosSesion : "inicia o cierra"

    Intersecciones {
        int Id PK
        nvarchar Codigo UK "A o B"
        nvarchar Nombre
        nvarchar Tipo "Fisica o Virtual"
    }
    Accesos {
        int Id PK
        int InterseccionId FK
        nvarchar Orientacion "Norte, Sur, Este u Oeste"
    }
    Sensores {
        int Id PK
        int AccesoId FK
        tinyint Posicion "1 a 3"
        decimal DistanciaCm
        nvarchar Ubicacion
    }
    Usuarios {
        int Id PK
        nvarchar NombreUsuario UK
        nvarchar HashContrasena
        nvarchar Perfil
        bit Habilitado
    }
    CambiosSemaforo {
        bigint Id PK
        int AccesoId FK
        nvarchar ColorAnterior
        nvarchar ColorNuevo
        datetime2 FechaUtc
        nvarchar Origen
    }
    EventosSensor {
        bigint Id PK
        int SensorId FK
        bit Detecta
        datetime2 FechaUtc
        nvarchar Origen
    }
    EventosFase {
        bigint Id PK
        int InterseccionId FK
        nvarchar Fase
        int AccesoActivoId FK "nulo en reposo, despeje y corredor"
        nvarchar Turno "Normal, Manual, Emergencia o Corredor"
        nvarchar MotivoFin "solo en los amarillos, desde la Fase 7"
        datetime2 FechaUtc
        nvarchar Origen
    }
    EventosCoordinacion {
        bigint Id PK
        nvarchar Tipo
        int AccesoId FK "solo en retenciones"
        nvarchar Motivo
        datetime2 FechaUtc
        nvarchar Origen
    }
    AccionesManuales {
        int Id PK
        int UsuarioId FK
        int AccesoId FK
        nvarchar Motivo
        nvarchar EstadoPrevio
        nvarchar Resultado
        nvarchar DetalleResultado
        datetime2 FechaUtc
        nvarchar Origen
    }
    SolicitudesEmergencia {
        int Id PK
        int SolicitanteId FK
        nvarchar TipoVehiculo
        nvarchar Descripcion
        int AccesoId FK
        nvarchar Estado
        datetime2 FechaRecepcionUtc
        datetime2 FechaVerdeUtc
        datetime2 FechaCierreUtc
        nvarchar AccionEjecutada
        int CerradaPorId FK
        nvarchar Origen
    }
    Parametros {
        nvarchar Clave PK
        nvarchar Valor
        nvarchar Descripcion
        datetime2 FechaModificacionUtc
        int ModificadoPorId FK
    }
    CambiosConfiguracion {
        bigint Id PK
        nvarchar Categoria "Parametro, Usuario o Simulacion"
        nvarchar Elemento
        nvarchar ValorAnterior
        nvarchar ValorNuevo
        nvarchar Detalle
        int UsuarioId FK
        datetime2 FechaUtc
    }
    EventosSesion {
        bigint Id PK
        int UsuarioId FK
        nvarchar Tipo "Inicio o Cierre"
        datetime2 FechaUtc
    }
```

## Qué guarda cada tabla (sección 9.2 de la especificación)

| Lo que pide la especificación | Tabla | Comentario |
|---|---|---|
| Usuarios | `Usuarios` | Nombre de usuario único, hash de la contraseña (nunca la contraseña), perfil y si la cuenta está habilitada |
| Intersecciones | `Intersecciones` | A (física) y B (virtual) |
| Accesos y sensores | `Accesos`, `Sensores` | 4 accesos por intersección y S1 a S3 por acceso, con su distancia (3, 9 y 15 cm) y ubicación |
| Estados semafóricos | `CambiosSemaforo` | Un registro por cada cambio de color (mensaje `luz`) |
| Eventos de sensores y fases | `EventosSensor`, `EventosFase` | Solo los cambios, no cada lectura por segundo (PC-17) |
| Acciones manuales | `AccionesManuales` | Usuario, acceso, motivo, estado previo, resultado y hora |
| Solicitudes de emergencia | `SolicitudesEmergencia` | Solicitante, vehículo, descripción, acceso, estado y las tres horas (recepción, verde y cierre) |
| Coordinación | `EventosCoordinacion` | Corredor activado o desactivado y retenciones, con su motivo (desde la Fase 6) |
| Configuración | `Parametros`, `CambiosConfiguracion` | Valores vigentes e historial de cambios con el usuario responsable. El historial también registra la administración de cuentas y los cambios del tráfico simulado (categoría `Simulacion`) |
| Sesiones | `EventosSesion` | Un registro por cada inicio o cierre de sesión |

La intersección de cada evento se obtiene por su acceso o su sensor. `EventosFase` guarda la intersección aparte porque en reposo, en despeje y en el corredor (Este y Oeste a la vez) no hay un solo acceso activo.

**Cambios de la Fase 6 (script `02_Fase6.sql`):**
- `EventosFase.Turno` acepta `Corredor`.
- `CambiosConfiguracion.Categoria` acepta `Simulacion`.
- `Parametros` tiene 4 filas nuevas: `CORACT`, `CORMAX`, `SATUR` y `RETMAX`.

No hay tablas ni columnas nuevas.

**Cambios de las Fases 6B y 7 (script `03_Fase7.sql`, 2026-12-06):**
- `EventosFase.MotivoFin`: por qué terminó el verde (`SinDemanda`, `Maximo`, `Manual`, `Emergencia` o `Coordinacion`), con su restricción CHECK. Se llena solo en los amarillos, con el campo `fin` del controlador (sección 5.6 de la especificación). Es nula en las demás fases, en las filas anteriores y con un firmware anterior a la 6B.
- Las emergencias (Fase 7B) usan la tabla `SolicitudesEmergencia` tal como estaba desde la Fase 3: `Estado` (pendiente, atendida, rechazada o cancelada), las tres horas, `AccionEjecutada` (lo último que hizo el sistema) y `CerradaPorId` (quien la rechazó o canceló).
- Los cambios de parámetros (Fase 7C) usan `Parametros` (`FechaModificacionUtc` y `ModificadoPorId`) y `CambiosConfiguracion` (categoría `Parametro`).

## Decisiones de diseño

- **Fechas en UTC**, con precisión de milisegundos (`datetime2(3)`). Las pone el servidor al recibir cada evento; las pantallas (emergencias, historial, rendimiento y parámetros) las muestran en hora de Santo Domingo (UTC−4).
- **Valores de lista como texto** (por ejemplo, `'Rojo'` o `'Administrador'`), con una restricción CHECK por columna que solo acepta los valores válidos. Así las consultas en SQL se leen sin traducir números.
- **Origen de los datos** en cada evento: `Real` (Arduino), `Emulado` (emulador de A) o `Simulado` (intersección B). Así nunca se mezclan datos reales con datos inventados.
- **Ningún borrado en cascada.** Los datos de referencia y el historial no se borran solos. Por eso, una cuenta que ya tiene historial no se puede eliminar; se deshabilita.
- **Parámetros como pares clave–valor.** Los tiempos usan las claves del comando `T` del firmware y se guardan en milisegundos. Agregar un parámetro nuevo (por ejemplo, los de la coordinación) no requiere cambiar las tablas.
- **Datos de referencia en la migración** (intersecciones, accesos, sensores y parámetros por defecto), para que queden en los scripts.
- **Sin usuarios en los scripts.** El primer administrador se crea aparte, para no poner contraseñas en el repositorio (PC-12).
- **Restricciones adicionales:** el color nuevo debe ser distinto del anterior; las horas de verde y de cierre de una emergencia no pueden ser anteriores a su recepción; los textos obligatorios no pueden quedar en blanco; S1 a S3 son las únicas posiciones de sensor válidas.
