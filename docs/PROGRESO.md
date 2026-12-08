# Progreso del proyecto — Semáforos Inteligentes (S.I.N.C.E.R.)

Bitácora del trabajo con Claude Code. Al empezar cada sesión se lee este archivo para continuar donde quedó. La especificación completa está en [ESPECIFICACION.md](ESPECIFICACION.md).

## Estado actual

| | |
|---|---|
| Fases esperando pruebas del equipo | **1** (luces y sensores de la maqueta), **4** (emulador y eventos `Real` en la base), **5** (P-07 y P-08 en el navegador), **6A** (script `02`, B y coordinación con el emulador), **6B** (firmware nuevo en la maqueta), **7A** (mapa en vivo), **7B** (emergencias) y **7C** (historial, rendimiento y parámetros), más el script `03` |
| Siguiente paso | Que el equipo ejecute el script `03` y haga las pruebas de 6B, 7B y 7C. La **Fase 8** (integración y pruebas P-01 a P-11) espera su confirmación y la maqueta armada |
| Última actualización | 2026-12-06 |

| Fase | Estado |
|---|---|
| 0. Reconocimiento | Terminada (2026-11-28) |
| 1. Firmware | Escrito y verificado en simulación. El equipo lo subió a la placa y se comunica por USB (2026-12-05). **Faltan** la prueba de luces, la de sensores y la lógica con carritos: los componentes todavía no están conectados |
| 2. Solución y esqueleto | Terminada. El equipo la ejecuta con F5 en Visual Studio (2026-12-05); falta confirmar el Explorador de pruebas |
| 3. Base de datos | Terminada. El equipo informa que la aplicación funciona con su SQL Server (2026-12-05) |
| 4. Comunicación serial | Terminada. El equipo comprobó la comunicación real: COM5 a 115200 y `/api/estado/a` con datos (2026-12-05). Faltan el emulador, las filas `Real` en la base y la prueba con carritos |
| 5. Usuarios y permisos | Terminada (2026-12-05); falta la prueba del equipo ([usuarios-y-permisos.md](usuarios-y-permisos.md)) |
| 6. Intersección B y coordinación | **6A terminada (2026-12-06):** B virtual, tráfico simulado y coordinación en el servidor, probadas con el emulador; falta la prueba del equipo ([interseccion-b-y-coordinacion.md](interseccion-b-y-coordinacion.md)). **6B escrita (2026-12-06):** comando `X`, corredor, retenciones y campo `fin` en el firmware; compila y pasa los 26 escenarios del simulador. **No está probada en la maqueta** |
| 7. Interfaz | **7A, 7B y 7C terminadas (2026-12-06):** mapa en vivo ([mapa-en-vivo.md](mapa-en-vivo.md)), emergencias ([emergencias.md](emergencias.md)) e historial, rendimiento y parámetros ([historial-rendimiento-y-parametros.md](historial-rendimiento-y-parametros.md)). Falta la prueba del equipo |
| 8. Integración y pruebas | Pendiente |

### Estructura actual de la carpeta raíz

```
Semaforos_Inteligentes.slnx              ← única solución (abrir con Visual Studio 2026)
dotnet-tools.json                        ← herramienta local dotnet-ef 10.0.15 (migraciones)
.gitignore
Semaforos_Inteligentes/
└── Semaforos_Inteligentes.ino           ← firmware (Arduino IDE), versión de la Fase 6B
src/
└── Semaforos_Inteligentes.Web/          ← aplicación ASP.NET Core MVC (.NET 10)
    ├── Controllers/                     ← Home (mapa en vivo), Estado (API), Emergencias, Rendimiento, Historial, Cuenta, Administracion (cuentas y parámetros) y Acciones
    ├── Entities/                        ← entidades (tablas)
    ├── Data/                            ← SemaforosContext, Configuraciones/ y Migraciones/ (Inicial, Fase6 y Fase7)
    ├── Services/
    │   ├── Arduino/                     ← ServicioArduino, conexiones (USB y emulador), Protocolo/
    │   ├── Motor/                       ← MotorInterseccion (mismas reglas que el firmware)
    │   ├── Simulacion/                  ← intersección B, tráfico simulado y escenarios
    │   ├── Coordinacion/                ← reglas y servicio de la coordinación A–B
    │   ├── Emergencias/                 ← solicitudes de emergencia: envío, avance y cierre (Fase 7B)
    │   ├── Historial/, Rendimiento/, Parametros/  ← pantallas de la Fase 7C
    │   ├── Estado/                      ← estado en memoria de A y B (gemelo digital)
    │   ├── Registro/                    ← cola de eventos y escritor a la base
    │   ├── Cuentas/                     ← permisos, cuentas, sesión y primer administrador
    │   ├── Acciones/                    ← turno manual (A o B)
    │   ├── BaseDatos/                   ← verificador de la conexión
    │   └── HoraLocal.cs                 ← hora de Santo Domingo para mostrar las fechas
    └── Models, Views, wwwroot           ← vistas y JavaScript de cada pantalla (mapa.js, emergencias.js, historial.js y rendimiento.js)
tests/
└── Semaforos_Inteligentes.Tests/        ← 324 pruebas automáticas (xUnit v3)
database/                                ← scripts SQL (00 a 03), generador y README
docs/
├── ESPECIFICACION.md, PROGRESO.md, guia-pines-y-cableado.md, modelo-de-datos.md
├── conexion-arduino.md, usuarios-y-permisos.md, interseccion-b-y-coordinacion.md, mapa-en-vivo.md
├── emergencias.md, historial-rendimiento-y-parametros.md
└── referencias/simulador-firmware/      ← simulador de la lógica del firmware (no está en la solución)
.claude/launch.json                      ← lo usa Claude Code para arrancar la web y verla; no afecta a Visual Studio
```

---

## Resultados informados por el equipo (2026-12-05)

La comunicación por USB (probada) y la maqueta física (todavía no) se anotan por separado. **La maqueta electrónica completa no está probada.**

| Prueba | Resultado |
|---|---|
| Subir el firmware al Mega | Hecho |
| Ejecutar la aplicación con F5 en Visual Studio | Funciona |
| Conectar la aplicación con su SQL Server | Funciona |
| Comunicación serie con el Arduino real (COM5, 115200, solo el cable USB) | Funciona: la aplicación recibe datos y `/api/estado/a` responde. Al arrancar, Visual Studio se detenía en un `TimeoutException` (sección siguiente) |
| Prueba de luces | **No realizada**: los LED no están conectados |
| Sensores y lógica con carritos | **No realizada**: los sensores no están conectados |
| Emulador | No realizada |
| Filas con `Origen = 'Real'` en la base y «Base de datos: Conectada y al día» | Sin confirmar |
| Explorador de pruebas de Visual Studio | Sin confirmar |

## `TimeoutException` al depurar (2026-12-05)

**Qué pasaba:** al pulsar F5 con el Arduino conectado, Visual Studio se detenía una o dos veces en `await Task.Run(() => serie.ReadLine(), cancelacion);`. Con F5 seguía, y la comunicación funcionaba.

**Respuestas a sus cinco preguntas:**

1. **¿Es esperado y está controlado?** Sí. Al abrir el puerto con DTR, el Mega se reinicia y pasa unos 6 s (prueba de luces y despeje) sin enviar líneas. `ReadLine` espera 5 s (`ReadTimeout`) y lanza `TimeoutException`. Su código la atrapaba y volvía a leer: no era un error real.
2. **¿Lo causa la configuración del depurador?** Sí. La excepción salía de la lambda (su código) hacia `Task.Run` (código de .NET) antes de llegar al `catch`. Con «Solo mi código», Visual Studio la trata como «no controlada por el código de usuario» y se detiene, aunque el programa sí la maneja.
3. **¿5 s es adecuado?** Sí. Es solo cada cuánto `ReadLine` se rinde y vuelve a intentar. La detección real de silencio es la del `ServicioArduino` (10 s). Con un reinicio de unos 6 s hay uno o dos tiempos de espera, que es lo que vieron.
4. **¿Hay problemas con `Task.Run` + `ReadLine` + cancelación?** `ReadLine` no se puede cancelar con el token: la cancelación se nota al vencer el tiempo de espera (5 s como máximo) o enseguida si el puerto se cierra. Es aceptable.
   - Si el depurador queda detenido más de 10 s, al continuar el servicio cree que el Arduino dejó de hablar y reconecta. Eso reinicia la placa (DTR). Es lo esperado.
5. **¿Cambiar el código o el depurador?** Se hizo el cambio mínimo en `ConexionSerie.LeerLineaAsync`: el `TimeoutException` se atrapa **dentro** de la tarea, que devuelve `null`, y el bucle vuelve a leer. El comportamiento es el mismo, pero la excepción ya no cruza a `Task.Run`, así que el depurador no se detiene.
   - No se tocó nada más de su implementación: `ReadTimeout` 5000, `WriteTimeout` 2000, DTR activo, RTS inactivo, la pausa de 500 ms y `DisposeAsync` siguen iguales.
   - Las demás excepciones (USB desconectado, puerto cerrado) siguen saliendo, así que el servicio marca «Sin conexión» y reconecta como antes.
   - Alternativa sin tocar el código: desmarcar esa opción del depurador para `System.TimeoutException` ([conexion-arduino.md](conexion-arduino.md), «Depurar con el Arduino conectado»).
   - **Sin verificar con la placa:** las pruebas automáticas usan conexiones falsas y no abren puertos. Lo prueba el equipo (ver «Pruebas pendientes del equipo»).

## Configuración revisada (2026-12-05, sin mostrar valores)

No se cambió ninguna configuración.

- **`appsettings.json`:**
  - `Arduino`: `Puerto = COM5`, `Baudios = 115200` y `UsarEmulador = false`.
  - La cadena de conexión `SemaforosInteligentes` ya no es el ejemplo: es la de su servidor (no contiene contraseña). Es la que usa la aplicación.
- **User secrets:**
  - `Arduino:Puerto = COM5` y `Arduino:UsarEmulador = false`.
  - Hay una cadena de conexión con el nombre `DefaultConnection`. La aplicación **no la lee**, porque busca `SemaforosInteligentes`: hoy no tiene efecto.
- **Firmware:** la lógica no cambió desde la Fase 1 (solo hay espacios al final de la línea 78) y compila con el mismo tamaño.
- **`database/scripts/01_Inicial.sql`:** se guardó de nuevo el 2026-12-02. La parte generada coincide con la migración y sigue en UTF-8 con BOM.
- **Vistas previas de Claude Code:** como `appsettings.json` ahora tiene la cadena real y el puerto, `.claude/launch.json` las sobrescribe con una base inexistente y sin puerto. Así Claude nunca se conecta a su SQL Server ni abre COM5.
- **Decisión del equipo (2026-12-05):** la cadena de conexión **no se mueve** de lugar. El equipo lo intentará más adelante; Claude no la toca.

---

## Fases 6B, 7B y 7C, y script `03` (2026-12-06)

Pedido del equipo: «puedes trabajar firmware y base de datos, también continúa con la parte 7B y todo lo que haga falta».
- Se aplicaron las propuestas 7B-1 a 7B-4 y 7C-1 a 7C-3 tal como estaban, porque no se pidió cambiarlas.
- Se paró antes de la Fase 8, que necesita la maqueta armada y la confirmación del equipo.

Guías y pruebas:
- **6B:** [interseccion-b-y-coordinacion.md](interseccion-b-y-coordinacion.md) (cargar el firmware) y la sección 7.10 de [guia-pines-y-cableado.md](guia-pines-y-cableado.md);
- **7B:** [emergencias.md](emergencias.md);
- **7C:** [historial-rendimiento-y-parametros.md](historial-rendimiento-y-parametros.md).

### Fase 6B — Firmware: coordinación A–B y motivo del fin del verde

**Qué se hizo:**
- **`Semaforos_Inteligentes.ino`:** lo mismo que ya tenía el motor en C# (sección 5.6), escrito con la misma estructura:
  - comando `X,<c>,<r>` (corredor o retenciones), que vale 3 s si no se confirma;
  - turno `CORREDOR` (Este y Oeste a la vez, solo los que tienen vehículos);
  - acceso retenido: no recibe verde normal ni manual y conserva su lugar en la fila;
  - campos `corr` y `ret` en el `estado`, y `fin` en cada amarillo (F0-10);
  - `M` se rechaza con el corredor pedido o activo, o para un acceso retenido;
  - `cambiarColor` sigue siendo el único candado, con una sola excepción: Este y Oeste juntos en el verde del corredor.
  - Los pines, la prueba de luces, los tiempos y el resto de la lógica no cambiaron.
- **Simulador del firmware** (`docs/referencias/simulador-firmware`): `Firmware.cs` copia los cambios línea por línea.
  - 6 escenarios nuevos (26 en total): el corredor corta el verde de Norte, el corredor solo con los accesos que tienen vehículos y su fin sin detección, la emergencia corta el corredor, el verde de Este se convierte sin cortarse, la retención y el formato de `X` con su vencimiento.
  - En cada milisegundo revisa además: dos verdes solo para Este y Oeste en el corredor; `fin` válido en cada amarillo; `corr` y `ret` en cada estado; ningún verde normal para un acceso retenido.
- **Motor en C# y protocolo:** las pruebas del motor ahora comprueban el motivo de cada amarillo; el lector y el escritor de JSON aceptan `fin` (y lo descartan si no es válido).
- **Textos:** el mapa y la coordinación dicen «firmware anterior a la Fase 6B» cuando la placa no envía `corr` y `ret`.

**Verificado:**
- `arduino-cli compile --fqbn arduino:avr:mega --warnings all`: sin advertencias. Usa 11 902 bytes de programa (4 %) y 1 259 bytes de RAM (15 %); antes eran 10 390 y 1 036.
- El simulador pasa los **26 escenarios**.

**No verificado:** en la maqueta. La placa tiene todavía el firmware de la Fase 1; hasta que suban el nuevo, la coordinación sigue aplicándose solo en B y Rendimiento muestra los verdes de A como «sin dato».

### Base de datos — script `03_Fase7.sql`

- Migración `Fase7`: columna `EventosFase.MotivoFin`, que puede quedar vacía, con su restricción CHECK. No hay tablas nuevas: las emergencias y los parámetros usan las tablas de la Fase 3.
- Script `database/scripts/03_Fase7.sql`, idempotente y con la protección contra `master`.
- El generador reescribió el `01` con los mismos renglones pero otros bytes: se restauró la copia del equipo (SHA-256 `91BA7BE2…`, el mismo de antes). El `02` quedó idéntico.
- **Hay que ejecutarlo antes de usar esta versión.** Mientras falte, la base no acepta los eventos de fase y el escritor descarta esos lotes; la aplicación sigue funcionando y el panel «Sistema» avisa.

### Fase 7B — Emergencias

**Qué se hizo:**
- **Pantalla «Emergencias»** (administrador, operador y solicitante):
  - formulario con intersección, acceso, tipo de vehículo y descripción breve, para el administrador y el solicitante;
  - lista «En curso» y «Terminadas» con estado, tiempos (recepción, verde y cierre), solicitante y lo que hizo el sistema;
  - se actualiza sola cada 2 s.
- **`ServicioEmergencias`** (servicio en segundo plano, cada 250 ms), con las reglas 7B-1 a 7B-3:
  - registra la solicitud y envía `E` enseguida; cada intersección atiende una a la vez;
  - detecta el verde de emergencia (pasa a «Atendida» con su hora) y su fin (hora de cierre);
  - reintenta cada 2 s sin conexión y reenvía si el controlador la pierde;
  - rechazar y cancelar envían `C` si hace falta.
- **Permiso nuevo `CancelarEmergencia`** (administrador y solicitante; el solicitante, solo las suyas). Rechazar sigue siendo del administrador y el operador.
- **Escenario «Ambulancia» de B** (7B-4): en «Tráfico simulado», solo para el administrador; crea una solicitud real en un acceso de B elegido al azar.
- Menú «Emergencias» para quienes pueden verla.

**Decisiones de detalle (avisar si quieren otra cosa):**
- Todos los que ven la pantalla ven todas las solicitudes; el solicitante solo cancela las suyas.
- Rechazar no pide motivo: queda quién la rechazó y cuándo.
- Una solicitud cancelada durante su verde queda «Cancelada», con la hora del verde que sí tuvo; Rendimiento la cuenta como atendida.
- Si la aplicación se reinicia, las solicitudes abiertas se cierran como «canceladas por el sistema», sin reenviarse.
- Una solicitud sin conexión espera indefinidamente: el operador puede rechazarla y quien la creó, cancelarla.
- El escenario «Ambulancia» no cambia el tráfico de B ni deja un cambio de configuración: la solicitud misma es el registro.

### Fase 7C — Historial, rendimiento y parámetros

**Qué se hizo:**
- **Rendimiento** (administrador, operador y visualizador), con periodo «sesión» o «un día» y A, B o las dos (7C-3):
  - indicadores: activaciones de sensores, turnos de verde, espera media hasta el verde y emergencias atendidas con su tiempo hasta el verde;
  - mapa de calor de la demanda por acceso;
  - «cómo terminó cada verde» con el campo `fin` (7C-1);
  - espera media por acceso, A y B.
  - Cada gráfica tiene su tabla y muestra el valor al pasar el mouse o con Tab. La pantalla aclara que se cuentan activaciones, no vehículos.
- **Historial** (los mismos perfiles): seis tipos de evento, filtros por tipo, intersección y día, y copia o descarga en CSV.
- **Parámetros** (Administración, solo el administrador; 7C-2):
  - los 12 parámetros en segundos, con sus límites;
  - se guardan con el usuario responsable y después se aplican: tiempos a A (`T`) y a B, coordinación sin reiniciar y desempate solo en B (PC-14);
  - el motor de B ahora puede cambiar el desempate en marcha.
  - Ya no hace falta reiniciar la aplicación para que B y la coordinación tomen parámetros nuevos (decisión de la Fase 6A).
- Menú «Rendimiento» e «Historial»; hora de Santo Domingo en todas las pantallas (`HoraLocal`).

**Decisiones de detalle (avisar si quieren otra cosa):**
- El historial muestra como máximo los 500 eventos más recientes del día elegido. La configuración y las sesiones aparecen solo con «A y B»; el corredor cuenta para A y para B.
- La espera hasta el verde solo se mide si empieza dentro del periodo y si el acceso tenía un color conocido; si los vehículos se van antes, no cuenta.
- Colores de las gráficas: A azul y B magenta, de la paleta de referencia de la guía de gráficas. Se saltó el naranja porque se confunde con el amarillo y el rojo de las luces; el violeta queda para la coordinación.
- Los parámetros se muestran con explicaciones propias en segundos (en la base, las descripciones hablan de milisegundos).

### Verificado (6B, 7B y 7C)

- Compila sin advertencias. **Pasan las 324 pruebas** (eran 236 al empezar), en cuatro corridas seguidas de 45 s a 1 min. Entre ellas:
  - **el servicio de emergencias**, vuelta por vuelta con controladores falsos:
    - envío inmediato, pendiente → en verde → atendida y cerrada;
    - una a la vez por intersección;
    - reintento sin conexión y reenvío si el controlador la pierde;
    - rechazo con y sin `C`; en verde no se rechaza pero se cancela;
    - solo el creador o el administrador cancelan;
    - cierre de las que quedaron abiertas al reiniciar; validaciones.
  - **la aplicación completa:**
    - permisos de cada perfil, también con peticiones directas (403);
    - una emergencia en B atendida con su verde (P-09);
    - una en A por el servicio del Arduino con el emulador;
    - rechazo sin conexión;
    - el solicitante no cancela la de otro;
    - datos inválidos;
    - escenario «Ambulancia» (y 403 para el operador).
  - **rendimiento:** indicadores, esperas, motivos, mapa de calor, filtro por intersección y periodo «sesión», con eventos conocidos.
  - **historial:** filtros, orden, día, CSV (comas, comillas y fórmulas).
  - **parámetros:** permisos, guardado con usuario y detalle, aplicación sin reiniciar en B, la coordinación y A (emulador), y 8 casos inválidos.
  - **el motor:** el desempate cambiado en marcha.
- **Colores** comprobados con `validate_palette.js` de la guía de gráficas, usando el `node.exe` que trae Visual Studio:
  - A azul y B magenta pasan en los dos temas; el magenta claro queda bajo 3:1 sobre blanco, por eso cada barra lleva su valor escrito y hay tabla;
  - la escala del mapa de calor pasa en los dos temas.
  - De paso se comprobaron las luces del diagrama de la 7A: pasan las pruebas de daltonismo y de visión normal. En el tema oscuro, el amarillo y el verde son más claros que la banda pensada para series, lo esperable en luces encendidas, y nunca se usan solos.
- **En el navegador integrado**, con un servidor temporal:
  - base en memoria de las pruebas, emulador de A y tráfico en A y B, con los eventos guardados en esa base;
  - sin tocar su SQL Server ni COM5;
  - en computadora (1024 px y 583 px) y en celular (375 px), en los dos temas.
  - **Emergencias:** una solicitud en B pasó sola de «Pendiente» a «En verde» (a los 4 s) y a «Atendida» (10 s de verde). El escenario «Ambulancia» creó la #2.
  - **Rendimiento:** con datos reales del tráfico: indicadores, mapa de calor, motivos y esperas; el globo con el valor funciona.
  - **Historial:** filtros y «Copiar como CSV»; esa prueba dejó en el portapapeles el CSV de la base de prueba.
  - **Parámetros:** EMG a 12 s, «A: aplicado. B: aplicado.».
  - Sin errores en la consola.
- **Detalles corregidos en esa revisión:**
  - la barra superior no cabía con cinco menús: ahora se pliega por debajo de 1200 px;
  - los botones grises casi no se veían en el tema oscuro;
  - las horas del mapa y de emergencias salían en formato de 12 horas;
  - el eje de la espera marcaba 12,5 y 37,5 s;
  - las descripciones de los parámetros decían «milisegundos»;
  - «Se guardaron 1 cambios».
- El servidor temporal y su prueba se borraron.

**No verificado:**
- Con su SQL Server: el script `03` y los datos reales en Rendimiento e Historial.
- El firmware 6B en la maqueta.
- Las emergencias con el Arduino real.
- Lo prueba el equipo con las guías de arriba.

---

## Fase 7A — Mapa en vivo (2026-12-06)

Respuesta del equipo: «Sí, avanza Fase 7». La fase se divide como se propuso:
- **7A:** mapa en vivo, la parte sin decisiones pendientes;
- **7B:** emergencias;
- **7C:** historial, rendimiento y parámetros.

Las dos últimas tienen preguntas abiertas («Preguntas para la 7B y la 7C»). Guía y pruebas: [mapa-en-vivo.md](mapa-en-vivo.md).

**Qué se hizo:**
- **Mapa en vivo (página inicial):** A y B dibujadas en SVG, unidas por la vía compartida. Muestran:
  - luces y sensores S1 a S3, y el lugar de cada acceso en la fila;
  - fase y segundos;
  - la banda del corredor, con su sentido, y los accesos retenidos;
  - vehículos simulados **solo en B**.
  - Sin datos actualizados, los semáforos se dibujan vacíos con un aviso.
- **Debajo de cada dibujo:** conexión, fase, fila, coordinación, emergencia, turno manual y escenario de tráfico.
- **Panel «Coordinación A–B»:** estado y explicación, medidores de los 6 sensores de cada sentido y las reglas con los tiempos vigentes.
- **Diagrama de tiempos:** las luces de los 8 accesos en los últimos 2 minutos.
  - El servidor guarda en memoria los cambios de luz de los últimos 3 minutos, con «sin datos» al perder la conexión, y los entrega en `GET /api/estado/luces` (exige sesión).
  - La altura también indica el color (verde alto, amarillo medio, rojo bajo), por quienes no distinguen bien el rojo del verde.
  - Tiene detalle al pasar el mouse y una tabla de cambios.
- **Turno manual:** el acceso también se elige tocando su semáforo en el mapa, o con Tab y Enter.
- **Tema claro u oscuro:** el botón de la barra lo cambia y el navegador lo recuerda; la primera vez se usa el del sistema.
  - Tipografía Bahnschrift, que viene con Windows.
  - Rojo, amarillo y verde solo para las luces; cian para los sensores y violeta para la coordinación.
- **Diseño adaptable:** en computadora, A y B lado a lado con los paneles a la derecha; en celular, todo en una columna con el menú plegado.
- **Menú:** «Mapa en vivo» y, para el administrador, «Administración».
- **Textos:**
  - el usuario se muestra como «visor (Visualizador)»;
  - el tráfico, como «Congestión Este–Oeste, intensidad media (4 vehículos por minuto)».
- Se quitaron las tarjetas provisionales de la Fase 6A: `inicio.js`, `TextosEstado` y `_TarjetaInterseccion`.
- Sin cambios en la base de datos, el protocolo ni el firmware.

**Verificado:**
- Compila sin advertencias. **Pasan las 236 pruebas** (antes eran 225). Entre ellas:
  - la historia de las luces: color al empezar la ventana y cada cambio; «sin datos» al perder la conexión; olvida lo de más de 3 minutos;
  - `/api/estado/luces`: 401 sin sesión y datos de A y B con el emulador;
  - cada perfil ve el mapa y solo los paneles que puede usar;
  - solo el dibujo de B tiene lugar para vehículos;
  - el tema está en todas las páginas.
- **En el navegador integrado**, con un servidor temporal: la base en memoria de las pruebas y el emulador, en `http://localhost:5199`, sin tocar su SQL Server ni COM5. Entrando como operador:
  - los dos temas, en computadora (1440 px) y en celular (375 px);
  - con «Congestión Este–Oeste» en A y B, el corredor se activó: banda violeta en A, la vía compartida y B, y Este y Oeste en verde;
  - a los 35 s terminó y quedó en pausa hasta atender a Norte de A y Norte de B; después volvió;
  - tocar el semáforo Sur de B eligió «B» y «Sur» en el formulario;
  - el turno manual se registró;
  - el diagrama dibujó los cambios.
  - Se corrigieron tres detalles: «ahora» cortado en el diagrama, el menú partido en dos líneas y el contraste de los botones en el tema oscuro.

**No verificado:**
- Con su SQL Server y con el Arduino. Lo prueba el equipo con [mapa-en-vivo.md](mapa-en-vivo.md).
- El validador de colores de la guía de gráficos no se pudo correr: Node.js no está instalado. Rojo, amarillo y verde son los colores reales del semáforo; por eso nunca se usan solos (posición en el semáforo, altura en el diagrama y textos).

---

## Fase 6A — Intersección B y coordinación en el servidor (2026-12-06)

El equipo respondió las preguntas de la Fase 6 el 2026-12-05 y aprobó dividirla:
- **6A:** B virtual y coordinación en el servidor, probadas con el emulador de A, sin tocar el firmware.
- **6B:** el comando de coordinación en el firmware, después de las pruebas de la maqueta.

Reglas completas y pruebas: [interseccion-b-y-coordinacion.md](interseccion-b-y-coordinacion.md).

**Respuestas del equipo (2026-12-05 y 2026-12-06):**
- **PC-06:** B está al este de A.
- **PC-07:** solo el administrador y el operador cambian el tráfico, el orden y los semáforos de B.
- **Tránsito denso:** los 6 sensores de un sentido llenos durante 4 s (hacia el este: Oeste de A y de B; hacia el oeste: Este de B y de A). El corredor tiene prioridad.
- **PC-01:** Este y Oeste en verde a la vez. Un acceso sin vehículos espera en rojo (Always-Red).
- **PC-02:** 35 s como máximo si esperan Norte o Sur. Sin nadie en Norte ni Sur, el corredor sigue. Después de cortarlo, no vuelve hasta atender a quienes esperaban.
- **Fin del corredor:** sin vehículos en Este y Oeste, en A y en B.
- **Emergencias:** una emergencia corta el corredor. Los turnos manuales se rechazan mientras dura.
- **PC-05:**
  - llena = 3 sensores durante 3 s;
  - retención de 20 s como máximo, y el acceso conserva su lugar en la fila;
  - sin retención con el corredor activo;
  - sin retención si el acceso que alimenta también está lleno, porque se espera el corredor (respuesta del 2026-12-06, al descubrir que la vía receptora se llenaba 1 s antes de que el corredor cumpliera sus 4 s).
- **PC-17:** solo se guardan los cambios, por ahora.
- **PC-18:** todo el equipo usa Visual Studio Community 2026; por ahora solo en local, quizás en GitHub más adelante.
- **F0-2:** se borró `Semaforos_Inteligentes.ino.txt`, que estaba vacío.
- **Cadena de conexión:** no se mueve.

**Qué se hizo:**
- **Motor en C# (`MotorInterseccion`):** comando `X,<c>,<r>` para pedir el corredor o retener accesos, turno `CORREDOR` y campos `corr` y `ret` en el estado (sección 5.6 de la especificación).
  - Si el servidor deja de confirmar durante 3 s, el motor vuelve solo al modo normal.
  - El candado de las luces admite una sola excepción: Este y Oeste juntos durante el corredor.
  - Lo usan B y el emulador de A. El firmware lo recibe en la 6B.
- **Intersección B (`SimuladorInterseccionB`):**
  - el mismo motor, con los tiempos y el desempate guardados, y tráfico simulado;
  - sus eventos se guardan con `Origen = 'Simulado'`;
  - acepta turnos manuales con los mismos comandos.
- **Escenarios de tráfico (PC-07):** normal, sin vehículos, solicitudes simultáneas, congestión Este–Oeste y vía receptora llena, en 4 intensidades.
  - Se aplican a B y, con el emulador, a A.
  - Cada cambio queda en `CambiosConfiguracion` (categoría `Simulacion`) con el usuario responsable.
  - Permiso nuevo: `ControlarSimulacion` (administrador y operador).
  - «Ambulancia» queda para la Fase 7.
- **Coordinación (`ReglasCoordinacion` y `ServicioCoordinacion`):**
  - cada 250 ms aplica las reglas confirmadas y le pide a cada intersección lo que corresponde (comando `X`, repetido cada segundo);
  - guarda cada activación o fin del corredor y cada retención en `EventosCoordinacion`, con su motivo;
  - a A solo le envía el comando si lo acepta (el emulador). Con el Arduino actual, la coordinación se aplica solo en B.
- **Turno manual** en A o en B. En A, el mensaje es el mismo de la Fase 5.
- **API:** `/api/estado` (A, B y coordinación) y `/api/estado/b`. Exigen sesión.
- **Página inicial:** tarjetas de A, B y coordinación que se actualizan cada segundo (`wwwroot/js/inicio.js`), selector de intersección en el turno manual y formulario de tráfico. Es provisional: el mapa en vivo llega en la Fase 7.
- **Base de datos:** migración `Fase6` y script `database/scripts/02_Fase6.sql`.
  - El script acepta el turno `Corredor` y la categoría `Simulacion`, y agrega los parámetros `CORACT`, `CORMAX`, `SATUR` y `RETMAX`.
  - No hay tablas nuevas. El equipo debe ejecutarlo.
  - El generador de scripts reescribía `01_Inicial.sql`; se restauró la copia del equipo, con sus mismos bytes. La parte generada no cambió.
- **Documentación:**
  - guía nueva [interseccion-b-y-coordinacion.md](interseccion-b-y-coordinacion.md);
  - en la especificación, las secciones 3, 5.6, 7.1, 7.2, 12 (P-11) y 13;
  - modelo de datos, permisos, conexión con el Arduino y `database/README.md`.

**Decisiones de detalle (avisar si quieren otra cosa):**
- Si un acceso ya estaba en verde cuando empieza su retención, ese verde no se corta; la retención se aplica a su próximo verde.
- Un turno manual aceptado justo antes de pedirse el corredor se atiende después del corredor.
- Los eventos del corredor llevan el origen de A (`Real` o `Emulado`); las retenciones en B, `Simulado`.
- B lee los parámetros al arrancar: si cambian `Parametros`, hay que reiniciar la aplicación (la pantalla de parámetros llega en la Fase 7).
- El emulador solo cambia de escenario si alguien lo elige; mientras tanto usa `EmuladorLlegadasPorMinuto`.

**Verificado:**
- Compila sin advertencias. **Pasan las 225 pruebas** (antes eran 151), estables en tres corridas seguidas de unos 24 s. Entre ellas:
  - **el motor**, milisegundo a milisegundo:
    - corredor desde el reposo, desde un verde de Norte (cortado al mínimo) y desde un verde de Este (sin cortarse);
    - Always-Red: Oeste se suma cuando llega un vehículo;
    - la emergencia corta el corredor; el turno manual se rechaza;
    - el corredor y la retención terminan solos sin la confirmación del servidor;
    - el acceso retenido conserva su lugar; la emergencia se atiende aunque esté retenido;
    - el formato del comando `X`.
    - En cada milisegundo se revisa que solo Este y Oeste estén en verde a la vez, y solo durante el corredor, con Norte y Sur en rojo.
  - **las reglas**, segundo a segundo:
    - 4 s con los 6 sensores, y 5 de 6 no alcanzan;
    - fin sin vehículos y fin a los 35 s con Norte o Sur esperando, con bloqueo hasta atenderlos;
    - sigue sin Norte ni Sur; la emergencia corta; sin datos de A hay pausa;
    - retención a los 3 s; máximo de 20 s; acceso que alimenta lleno; corredor activo;
    - A sin el comando.
  - **la aplicación completa:**
    - B simulada y sus eventos `Simulado`;
    - permisos del tráfico: 403 para el visualizador y el solicitante, también con petición directa;
    - registro de los cambios con el usuario; valores inválidos rechazados;
    - turno manual en B rechazado y aceptado;
    - **con el emulador:** el corredor se activa en A y en B, sigue activo después de los 3 s del controlador y se registra; la vía receptora llena en B retiene el Oeste de A.
- **En el navegador integrado**, con el emulador y una base inexistente a propósito:
  - la aplicación arranca, B funciona y la coordinación usa los valores por defecto sin errores;
  - sin sesión, `/api/estado` y `/api/estado/b` responden 401.
  - La página con sesión se generó con la base en memoria y se revisó: tarjetas de A, B y coordinación con el corredor activo.
  - `inicio.js` actualiza las tarjetas con datos reales del JSON.

**No verificado:**
- Con su SQL Server: el script `02` y las filas nuevas.
- La coordinación con el Arduino real (llega en la 6B).
- Lo prueba el equipo con [interseccion-b-y-coordinacion.md](interseccion-b-y-coordinacion.md).

---

## Fase 5 — Usuarios y permisos (2026-12-05)

Con las propuestas aprobadas por el equipo («Sí, avanza Fase 5»):
- **PC-12:** primer administrador desde los *user secrets*;
- **F0-11:** las cuentas con historial se deshabilitan, no se eliminan;
- **PC-04:** el operador rechaza emergencias pero no las crea.

Guía completa y pruebas: [usuarios-y-permisos.md](usuarios-y-permisos.md).

**Qué se hizo:**
- **Inicio y cierre de sesión** (`CuentaController`, `ServicioCuentas`): cookie de 8 h, contraseñas solo como hash y registro en `EventosSesion`.
  - El mensaje es el mismo si la cuenta no existe o si la contraseña está mal.
  - «Deshabilitada» solo se dice con la contraseña correcta.
- **Permisos** (`Services/Cuentas/Permisos.cs`): una sola tabla (sección 8.1). De ella salen las políticas que comprueba el servidor y la tabla «Permisos por perfil».
  - Todo exige sesión, salvo la página de inicio de sesión.
  - Las páginas prohibidas llevan a «Acceso denegado»; las acciones POST y la API responden 403, o 401 sin sesión.
- **Sesión revisada en cada petición** (`ValidadorSesion`):
  - una cuenta deshabilitada o eliminada pierde la sesión;
  - un perfil cambiado se aplica enseguida;
  - si la base no responde, la sesión se cierra.
- **Primer administrador** (`CreadorAdministradorInicial`): al arrancar, si no hay ningún administrador, lo crea con `AdminInicial` de los *user secrets* y lo anota en `CambiosConfiguracion`. Nunca registra la contraseña.
- **Administración de cuentas** (`AdministracionController` y sus vistas): lista, crear, modificar (perfil, estado y contraseña), habilitar, deshabilitar, eliminar (solo sin historial) y la tabla de permisos.
  - Siempre queda al menos un administrador habilitado.
  - Nadie cambia su propio perfil ni deshabilita o elimina su propia cuenta.
  - Cada cambio queda en `CambiosConfiguracion` con el administrador responsable, nunca con la contraseña.
- **Turno manual provisional** (`AccionesController`, `ServicioAccionesManuales`): tarjeta en la página inicial para el administrador y el operador.
  - Registra la orden en `AccionesManuales` **antes** de enviarla. Si no puede registrarla, no la envía.
  - Envía `M,X` con `ComandoControlador` y guarda el resultado.
  - En la Fase 7 pasará al panel del mapa en vivo.
- `/api/estado/a` ahora exige sesión (cualquier perfil).
- Todos los formularios POST exigen el token antifalsificación (filtro global).
- Sin cambios en la base de datos: no hubo migración ni script nuevo.
- Se corrigió un texto viejo de la página inicial: «La conexión real con el Arduino se implementa en la Fase 4».

**Verificado:**
- Compila sin advertencias. **Pasan las 151 pruebas** (antes eran 77). Entre ellas:
  - **P-07:**
    - sin sesión, las páginas llevan al inicio de sesión y las acciones responden 401;
    - el visualizador y el solicitante reciben 403 al pedir un turno manual, crear una cuenta o deshabilitar otra, aunque la petición lleve un token válido; no se registra nada;
    - el operador no puede administrar cuentas;
    - un formulario sin token se rechaza.
  - **P-08:**
    - el administrador crea una cuenta, y esa cuenta entra con su perfil;
    - el cambio de perfil se aplica en la sesión que ya estaba abierta;
    - deshabilitar cierra la sesión abierta, y habilitar devuelve el acceso;
    - el cambio de contraseña no se guarda en el historial;
    - la cuenta sin historial se elimina y la que tiene historial no (F0-11);
    - el administrador no puede quitarse el perfil, deshabilitarse ni eliminarse.
  - El primer administrador se crea una sola vez al arrancar. Sin `AdminInicial`, la página de inicio de sesión explica qué hacer.
  - El turno manual queda registrado con el usuario, el acceso, el estado previo y el resultado:
    - sin Arduino: «No hay conexión»;
    - con el emulador: la respuesta del controlador, «Sin vehiculos detectados en N».
- Las pruebas usan una base **en memoria** de EF Core (paquete `Microsoft.EntityFrameworkCore.InMemory`, solo en el proyecto de pruebas). Ninguna toca su SQL Server ni abre un puerto COM.
- En el navegador integrado de Claude, con una base inexistente a propósito y sin puerto:
  - la página de inicio de sesión se ve con sus estilos y avisa que la base no responde;
  - un intento de entrar muestra el error, sin romper la aplicación;
  - sin sesión, `/api/estado/a` y el turno manual responden 401.

**No verificado:** los recorridos con sesión, en un navegador real y con su SQL Server, porque aquí no hay una base con cuentas. Lo prueba el equipo con [usuarios-y-permisos.md](usuarios-y-permisos.md), sección «Pruebas para cerrar la Fase 5».

---

## Fase 4 — Comunicación serial (2026-11-29)

Con las propuestas aprobadas por el equipo: PC-19 (puerto en los *user secrets*), PC-16 (emulador con aviso visible), PC-15 (reenviar los tiempos tras cada reinicio) y PC-13 (consulta periódica).

**Qué se hizo:**
- **Protocolo** (`Services/Arduino/Protocolo/`): mensajes con tipos (`inicio`, `estado`, `fase`, `luz`, `sensor`, `resp` y `config`), lector y escritor de JSON idénticos al firmware.
  - Los comandos (`ComandoControlador`) solo se pueden crear con valores validados: el servidor nunca reenvía al puerto un texto escrito por un usuario (6.3.11).
  - Los límites de `T` son los mismos del firmware.
- **Motor de intersección** (`Services/Motor/MotorInterseccion.cs`): las mismas reglas del firmware en C#, con la misma estructura que el `.ino`. El orden de desempate es configurable, para la intersección B.
- **Emulador de A** (`ConexionEmulada`): el motor más un tráfico simulado (`GeneradorTrafico`: vehículos que llegan al azar, esperan en rojo y cruzan en verde). Habla el mismo protocolo que el Arduino. Se activa solo con `Arduino:UsarEmulador = true`, y entonces todas las páginas muestran el aviso «Modo emulador».
- **Conexión USB** (`ConexionSerie`, con `System.IO.Ports` 10.0.15): abre el puerto con DTR activo, lo que reinicia el Mega como lo hace el Monitor Serie. El equipo ajustó después sus tiempos de espera y la pausa tras abrir (ver «`TimeoutException` al depurar»).
- **`ServicioArduino`**: servicio en segundo plano y único dueño de la conexión.
  - Lee las líneas, descarta las inválidas (las cuenta), actualiza el estado en memoria y pone los cambios en la cola de eventos.
  - Envía los comandos de a uno (`SemaphoreSlim`) y espera su respuesta 2 s como máximo.
  - Si la conexión se corta o el controlador calla 10 s, la marca «Sin conexión» y reintenta cada 3 s.
  - Al recibir `inicio` (o el primer mensaje), reenvía los tiempos de la tabla `Parametros` y los comprueba con `K` (PC-15).
- **Estado en memoria** (`EstadoIntersecciones`): lo que verá el gemelo digital. Si no hay conexión o el último mensaje tiene más de 3 s, **no devuelve luces** (sección 3).
- **Endpoint JSON** `GET /api/estado/a`. Solo lee; no envía nada al Arduino. Desde la Fase 5 exige sesión.
- **Registro de eventos**: `ColaEventos` (`Channel<T>` con capacidad para 10 000 eventos) más `EscritorEventos` (servicio en segundo plano).
  - Guarda en `CambiosSemaforo`, `EventosSensor` y `EventosFase`, por lotes, con la hora del servidor en UTC y el origen `Real` o `Emulado`.
  - Si la base no responde, reintenta 3 veces y descarta el lote; la aplicación sigue funcionando.
- **Página inicial:** tarjeta «Intersección A» con la conexión, el origen y la fase.
- **Documentación:** [conexion-arduino.md](conexion-arduino.md), con la configuración del puerto, el emulador, el JSON, las consultas para ver los eventos, las pruebas y los problemas comunes.

**Decisiones de detalle:**
- Al abrir el puerto se activa DTR: el Mega se reinicia, hace la prueba de luces y el servidor espera `inicio`. Así siempre arranca de un estado conocido.
- La sincronización de tiempos hace dos pasadas, porque `VMIN` y `VMAX` se validan entre sí.
- El estado en memoria se actualiza también con `luz`, `sensor` y `fase`, sin esperar al `estado` de cada segundo.
- Tiempos configurables en `OpcionesArduino`: reconexión 3 s, espera de respuesta 2 s, silencio máximo 10 s y tráfico del emulador de 4 vehículos por minuto en cada acceso.

**Verificado:**
- Compila sin advertencias. **Pasan las 77 pruebas** (estables en tres corridas seguidas, unos 6 s cada una). Entre ellas:
  - **los 20 escenarios del simulador del firmware aplicados al motor en C#, con los mismos tiempos**: el motor y el Arduino siguen las mismas reglas;
  - cada tipo de línea del firmware se lee y se vuelve a escribir idéntica, y las líneas inválidas se descartan;
  - con el emulador, el servicio se conecta, reenvía un `VMAX` guardado distinto (15000) y lo comprueba con `K`; rechaza un turno manual sin vehículos y atiende una emergencia;
  - reconexión cuando el controlador calla o se corta; comando sin respuesta; solo se escriben comandos del protocolo;
  - el estado no muestra luces sin conexión o con datos viejos;
  - el escritor guarda los eventos y descarta el lote tras 3 fallos;
  - el endpoint funciona con y sin emulador, y el aviso «Modo emulador» aparece solo cuando corresponde.
- La aplicación se ejecutó con el emulador y se miró en el navegador: aviso visible, intersección A «Conectado» con el tráfico cambiando, `/api/estado/a` con datos coherentes y sin errores. Como la base apuntaba a propósito a una dirección sin servidor, el escritor reintentó y descartó los lotes sin afectar la aplicación.

**Comprobado después por el equipo (2026-12-05):** la conexión con el Arduino real por USB (COM5). **Falta:** el emulador, los eventos guardados con `Origen = 'Real'` y la prueba con carritos ([conexion-arduino.md](conexion-arduino.md), «Pruebas para cerrar la Fase 4»).

---

## Fase 3 — Base de datos (2026-11-29)

- EF Core 10.0.15 (`SqlServer`, `Design` y `Tools`) y `dotnet-ef` como herramienta local.
- 13 entidades que cubren la sección 9.2. Explicación y diagrama: [modelo-de-datos.md](modelo-de-datos.md).
- `SemaforosContext` con 30 restricciones CHECK, 4 índices únicos, fechas `datetime2(3)` en UTC y ningún borrado en cascada.
- Datos de referencia: intersecciones A y B, 8 accesos, 24 sensores y 8 parámetros. No hay usuarios.
- Migración `Inicial`. Scripts `00_crear_base_de_datos.sql` y `01_Inicial.sql` (idempotente, con protección contra `master`, UTF-8 con BOM), generados con `database/generar-scripts.ps1`.
- Cadena de ejemplo con un servidor inexistente (`NOMBRE_DEL_SERVIDOR`); la real va en los *user secrets* ([database/README.md](../database/README.md)).
- Tarjeta «Base de datos» en la página inicial.
- **SQL Server en esta computadora:** hay una instancia `MSSQLSERVER` en ejecución que **Claude Code nunca usa**. Las cadenas de la fábrica de migraciones, de las pruebas y de las vistas previas de Claude apuntan a servidores que no existen o a un puerto cerrado.
- **Decisiones por defecto:**
  - PC-17: solo se guardan los cambios.
  - F0-7: la base se llama `SemaforosInteligentes`.
  - F0-11: las cuentas con historial se deshabilitan, no se eliminan (confirmada el 2026-12-05).
  - Los parámetros son pares clave–valor.

**Qué debía probar el equipo** (paso a paso en [database/README.md](../database/README.md)):
1. Ejecutar `00` (si hace falta) y `01` con SSMS.
2. Comprobar con las consultas del README.
3. Poner la cadena de conexión en los *user secrets*.
4. Pulsar F5 y ver «Conectada y al día».

El equipo informa que la aplicación funciona con su SQL Server (2026-12-05).

---

## Fase 2 — Solución y esqueleto (2026-11-28)

- Proyecto web movido a `src/Semaforos_Inteligentes.Web/` con Visual Studio cerrado. Proyecto de pruebas en `tests/` con xUnit v3 (ejecutor VSTest) y `Mvc.Testing`. Solución `.slnx` con carpetas para `database`, `docs` y `firmware`.
- Interfaz en español, configuración `Arduino` y `.gitignore`.

**Qué debe probar el equipo:**
1. Abrir `Semaforos_Inteligentes.slnx` con Visual Studio 2026.
2. Pulsar **F5**. Si pide confiar en el certificado HTTPS, aceptar. Si avisa que no puede iniciar un proyecto de pruebas: clic derecho en `Semaforos_Inteligentes.Web` → **Establecer como proyecto de inicio**.
3. **Prueba → Explorador de pruebas → Ejecutar todas las pruebas**: deben pasar todas (324 desde la Fase 7C).

---

## Fase 1 — Firmware

Escrito desde cero (F0-1) en `Semaforos_Inteligentes/Semaforos_Inteligentes.ino`. Las reglas del protocolo y de la lógica están en la sección 5.6 de la especificación, y la guía de armado y pruebas en [guia-pines-y-cableado.md](guia-pines-y-cableado.md).

- **1A:** pines confirmados, prueba de luces y sensores con antirrebote. No usa `LED_BUILTIN`, `Serial3` ni los pines 0 y 1 (PC-09).
- **1B:** Always-Red, fila con desempate, verde mínimo, extensión y máximo, transición segura, turno manual, emergencia y tiempos. Todos los cambios de color pasan por `cambiarColor()`.
- **Decisiones de diseño:**
  - arranca con 1 s de despeje;
  - un turno manual y una emergencia a la vez;
  - `M` o `E` para el acceso en verde lo convierten en ese turno;
  - un acceso sin detección sale de la fila;
  - al llegar a `VMAX` el verde termina aunque nadie espere.
- **Verificado:** compila sin advertencias (10 390 bytes; 1 036 bytes de RAM). Pasa los 20 escenarios del simulador, que ahora también se aplican al motor en C#.
- **Comprobado por el equipo (2026-12-05):** el firmware se sube a la placa y se comunica por USB.
- **No verificado:** las luces, los sensores y la lógica con carritos (secciones 6 y 7 de la guía), porque los componentes todavía no están conectados.

---

## Fase 0 — Inventario (2026-11-28)

- Había solo la plantilla MVC de Visual Studio 2026 (.NET 10) y un archivo vacío `Semaforos_Inteligentes.ino.txt`. No había firmware, ni archivos del diseño descartado, ni prototipo HTML, ni repositorio Git.

| Herramienta en la computadora revisada | Comentario |
|---|---|
| Visual Studio Community 2026 (18.12) | Trae Git incorporado |
| SDK de .NET 11.0.100; runtimes 10.0.15 y 11.0.0 | Compila .NET 10 sin problema |
| `arduino-cli` 1.6.0 y núcleo `arduino:avr` 1.8.8 | Comprueba que el firmware compila |
| Sin compilador de C++ (WSL sin distribución) | Por eso se usa el simulador en C# |
| SQL Server `MSSQLSERVER` y SqlLocalDB | **Claude Code no se conecta a ellos** |
| Puerto `COM3` = Intel AMT | **No es el Arduino** (el Arduino está en `COM5`) |

---

## Decisiones

### Confirmadas por el equipo

- **F0-1 (2026-11-28):** no hay firmware anterior; se escribe desde cero.
- **F0-3 (2026-11-28):** nombres de fases y turnos, campo `t` y formatos de `resp` y `config` (sección 5.6).
- **F0-4 / PC-03 (2026-11-28):** turno manual rechazado sin vehículos; emergencia atendida aunque no los haya.
- **F0-5 / PC-20 y PC-18 (2026-11-28):** nombres del equipo, solución `.slnx`, `src/` y `tests/`, y .NET 10.
- **PC-11 (2026-11-29):** cookies con tabla propia `Usuarios` y `PasswordHasher<T>`.
- **PC-19, PC-16, PC-15 y PC-13 (2026-11-29):** puerto en los *user secrets*, emulador con aviso visible, reenvío de los tiempos tras cada reinicio y consulta periódica.
- **PC-12, F0-11 y PC-04 (2026-12-05):**
  - el primer administrador se crea con `AdminInicial` de los *user secrets*;
  - solo se eliminan las cuentas sin historial;
  - el operador rechaza emergencias pero no las crea.
- **Fase 6 (2026-12-05 y 2026-12-06):** PC-06, PC-07, umbral de tránsito denso, PC-01, PC-02, fin del corredor, prioridad de las emergencias, PC-05, división 6A/6B, PC-17, PC-18 y F0-2. El detalle está en la sección «Fase 6A».
- **La cadena de conexión no se mueve (2026-12-05).** El equipo la deja en `appsettings.json` y la moverá más adelante, si quiere.
- **7B-1 a 7B-4 y 7C-1 a 7C-3 (2026-12-06):** se aplicaron tal como se propusieron, porque el equipo pidió seguir con la 7B «y todo lo que haga falta» sin pedir cambios. También F0-10 (campo `fin`) y la 6B en el firmware, por el mismo pedido.
- Las demás decisiones confirmadas están en la sección 13 de la especificación.

### Supuestos que se usan mientras el equipo no indique otra cosa

- Sensores activos en bajo (PC-08) y los límites de `T` de la propuesta F0-9.
- Las decisiones de diseño del firmware, del modelo de datos, de la comunicación serial y de las cuentas.
- Las dos opciones de alimentación de la guía de cableado (PC-10).
- La tabla de permisos es fija en el código (sección 8.1) y se muestra en solo lectura.
- Las decisiones de detalle de la Fase 6A (sección «Fase 6A»): un verde en curso no se corta por una retención. Desde la 7C, los parámetros ya no se leen solo al arrancar: se aplican al guardarlos.
- Las decisiones de detalle de las Fases 7B y 7C (sección «Fases 6B, 7B y 7C»).

---

## Preguntas abiertas

### Pruebas pendientes del equipo

1. **Script `03_Fase7.sql`:** ejecutarlo (después del `02`) antes de usar esta versión ([database/README.md](../database/README.md)).
2. **Fases 7B y 7C:** con el emulador: permisos, una emergencia en B de principio a fin, rechazar y cancelar, el escenario «Ambulancia», Rendimiento con unos minutos de tráfico, el historial con sus filtros y el CSV, y un cambio de parámetros ([emergencias.md](emergencias.md) y [historial-rendimiento-y-parametros.md](historial-rendimiento-y-parametros.md)).
3. **Fase 6B (firmware):** subir el `.ino` nuevo al Mega y comprobar con `?` que el `estado` trae `corr` y `ret` ([interseccion-b-y-coordinacion.md](interseccion-b-y-coordinacion.md), «Cargar el firmware 6B en el Mega»). Con los componentes conectados, la prueba 7.10 de la [guía de cableado](guia-pines-y-cableado.md).
4. **`TimeoutException`:** con el Arduino conectado, pulsar F5 tres veces (con Shift+F5 entre una y otra).
   - Visual Studio no debe detenerse en `ConexionSerie`.
   - En el mapa, debajo de A, debe decir «Conexión: Conectado» en unos 7 s.
   - Si se detiene, avisar con el texto exacto de la excepción.
5. **Fase 7A:** el mapa en vivo con el emulador: perfiles, corredor, elegir el acceso tocando el semáforo, «sin datos», tema y vista de celular ([mapa-en-vivo.md](mapa-en-vivo.md), «Pruebas para cerrar la Fase 7A»).
6. **Fase 6A:** ejecutar `database/scripts/02_Fase6.sql` y, con el emulador, probar B, los permisos del tráfico, el corredor, la retención, el turno manual en B y las consultas SQL ([interseccion-b-y-coordinacion.md](interseccion-b-y-coordinacion.md), «Pruebas para cerrar la Fase 6A»).
7. **Fase 5:** P-07 y P-08 en el navegador, más las consultas SQL ([usuarios-y-permisos.md](usuarios-y-permisos.md)).
8. **Fase 4:** el emulador y las filas con `Origen = 'Real'` en la base ([conexion-arduino.md](conexion-arduino.md)).
9. **Fase 1, cuando conecten los componentes:** prueba de luces, sensores y lógica con carritos (sección 7 de la guía de cableado).
10. **Explorador de pruebas:** deben pasar las 324.

### Propuestas de la 7B y la 7C (aplicadas el 2026-12-06)

Se aplicaron tal como estaban. Si quieren otra cosa en alguna, díganlo: se cambia sin rehacer lo demás.

| ID | Pregunta | Propuesta |
|---|---|---|
| 7B-1 | ¿Cómo avanza una solicitud de emergencia? | Se envía al controlador enseguida (no espera aprobación). Queda «Pendiente» hasta que su acceso recibe el verde y entonces pasa a «Atendida». Si esa intersección ya atiende otra emergencia, la nueva espera su turno en el servidor, porque el controlador atiende una a la vez |
| 7B-2 | ¿Quién rechaza y cuándo? | El administrador y el operador (PC-04), solo mientras está «Pendiente». Si ya se había enviado, se manda `C` al controlador |
| 7B-3 | ¿Quién cancela? | Quien la creó y el administrador, mientras esté pendiente o en verde (con `C`) |
| 7B-4 | Escenario «Ambulancia» de B | Crea una solicitud de emergencia real en B a nombre de quien lo elige. Por eso solo lo usa el administrador: el operador no crea emergencias (PC-04) |
| 7C-1 (F0-10) | «Cómo terminó cada verde»: sin demanda, máximo, orden manual o coordinación | Agregar el campo `motivo` al mensaje `fase` del motor en C# ahora, y al firmware en la 6B. Hasta entonces, con el Arduino real esos verdes aparecen como «sin dato» |
| 7C-2 | ¿Qué parámetros se editan y cómo se aplican? | Todos los de `Parametros`, con sus límites. Los tiempos se envían enseguida a A (comando `T`) y a B. Los de coordinación se aplican sin reiniciar. `DESEMPATE` solo cambia B mientras el firmware no tenga el comando (PC-14). Cada cambio queda en `CambiosConfiguracion` |
| 7C-3 | Rendimiento: «periodo de una sesión o un día» | «Sesión»: desde que arrancó la aplicación. «Día»: un día elegido, en hora de Santo Domingo. Se puede ver A, B o las dos |

La **Fase 6B** (firmware) se escribió el 2026-12-06 porque el equipo lo pidió («puedes trabajar firmware…»). Sigue sin probarse en la maqueta.

### Preguntas

| ID | Pregunta | Propuesta |
|---|---|---|
| Tabla de permisos | ¿Debe poder editarse desde la aplicación? | No por ahora: es la tabla de la sección 8.1. Editarla exigiría una tabla nueva y una migración |

**No bloquean:**
- F0-7: versión de su SQL Server.
- PC-08: modelo de los sensores.
- PC-09: LED «L» y pines 14 y 15.
- PC-10: reinicios con todo conectado.
- F0-9: límites de `T`.
- F0-6: crear un repositorio Git (el equipo dice que quizás lo suban a GitHub más adelante).

### Para fases posteriores

| ID | Tema | Fase |
|---|---|---|
| F0-10 | Campo `motivo` en el mensaje `fase` para «cómo terminó cada verde». **Hecho el 2026-12-06: campo `fin` en el motor y en el firmware 6B** | 7 |
| PC-14 | Cambiar el orden de desempate en A. **En B se cambia desde la 7C; en A haría falta un comando nuevo en el firmware** | — |
| F0-8 | Prototipo HTML de la interfaz (en `docs/referencias/`) | 7 |
| PC-17 | Guardar también el estado sin cambios (cada lectura): el equipo podría pedirlo más adelante | — |

---

## Registro de sesiones

### 2026-11-28 — Sesión 1

- Fase 0 (respuesta F0-1), Fase 1 (respuestas F0-3 y F0-4) y Fase 2 (respuestas F0-5 y PC-18).

### 2026-11-29 — Sesión 2

- Respuesta PC-11. **Fase 3:** modelo de datos, migración, scripts y verificador de la base. Se detectó una instancia de SQL Server en esta computadora; no se usó.
- Respuesta «Sí, avanza Fase 4» (PC-19, PC-16, PC-15 y PC-13). **Fase 4:** protocolo, motor en C#, emulador, servicio serial, estado en memoria, endpoint JSON, registro de eventos y 52 pruebas nuevas (77 en total).
- No se modificó ni borró ningún archivo del equipo.

### 2026-12-05 — Sesión 3

- Resultados del equipo:
  - el firmware está subido;
  - hay comunicación serie real en COM5 a 115200;
  - la aplicación funciona con F5 y con su SQL Server;
  - las luces y los sensores todavía no están conectados.
- Análisis del `TimeoutException` y cambio mínimo en `ConexionSerie.LeerLineaAsync`. El resto de la implementación del equipo quedó igual.
- Revisión de la configuración, sin mostrar valores; no se cambió nada.
- Respuesta «Sí, avanza Fase 5» (PC-12, F0-11 y PC-04). **Fase 5:** inicio de sesión, permisos, primer administrador, administración de cuentas, turno manual provisional y pruebas nuevas (151 en total; antes eran 77).
- **Archivos existentes modificados por Claude:**
  - `ConexionSerie.cs` (solo `LeerLineaAsync`) y `Program.cs`;
  - `HomeController`, `EstadoController` e `InicioViewModel`;
  - las vistas `_Layout`, `_ViewImports` y `Home/Index`;
  - las pruebas `FabricaAplicacion`, `PaginaInicialTests` y `EndpointEstadoTests`, y el proyecto de pruebas;
  - el `.slnx` y la documentación.
- **No se modificaron** `appsettings.json`, los *user secrets*, el firmware ni los scripts SQL.

### 2026-12-05 y 2026-12-06 — Sesión 4

- Respuestas del equipo a las preguntas de la Fase 6 (2026-12-05) y dos aclaraciones más:
  - el 2026-12-05: fin del corredor, prioridad de las emergencias, la regla de 20 s y Always-Red;
  - el 2026-12-06: la retención no se aplica si el acceso que alimenta también está lleno.
- Decisiones: no mover la cadena de conexión; borrar el `.ino.txt` vacío (hecho); solo cambios en la base (PC-17); todo el equipo usa Visual Studio Community 2026.
- **Fase 6A:** motor con corredor y retención, intersección B, escenarios de tráfico, coordinación en el servidor, API, página inicial, migración y script `02`. 74 pruebas nuevas (225 en total).
- **Archivos existentes modificados por Claude:**
  - el motor y el protocolo: `MotorInterseccion`, `MensajesControlador`, `LectorMensajes`, `EscritorMensajes`, `CodigosProtocolo` y `ComandoControlador`;
  - `ServicioArduino`: solo implementa la interfaz común `IControladorInterseccion`; la lectura y la reconexión no cambiaron;
  - `ConexionEmulada`, `FabricaConexiones`, `ProveedorParametros`, `GeneradorTrafico`, `EstadoIntersecciones` y `VistaInterseccion`;
  - `ServicioAccionesManuales`, `Permisos`, `RegistrosEvento` y `AlmacenEventos`;
  - las entidades `Enumeraciones` y `EventoCoordinacion` (solo un comentario), y `ConfiguracionParametro`;
  - `AccionesController`, `EstadoController`, `HomeController`, `InicioViewModel`, `FormulariosCuentas`, `Program.cs` y las vistas `Home/Index` y `_ViewImports`;
  - las pruebas `SimuladorMotor`, `Ayudas`, `FabricaAplicacion`, `SeguridadTests`, `ModeloDatosTests` y `ProtocoloTests`;
  - la especificación, el `.slnx` y la documentación.
- **Borrado (con permiso):** `Semaforos_Inteligentes.ino.txt` (0 bytes).
- **No se modificaron** `appsettings.json`, los *user secrets*, el firmware ni `01_Inicial.sql`. El generador lo reescribió y se restauró la copia del equipo.
- Respuesta «Sí, avanza Fase 7». **Fase 7A (mapa en vivo):** dibujos de A y B, coordinación, diagrama de tiempos con la historia de las luces en memoria, turno manual tocando el semáforo, tema claro u oscuro y diseño para celular. 11 pruebas nuevas (236 en total).
  - **Archivos existentes modificados:** `EstadoIntersecciones`, `VistaInterseccion`, `ConsultaEstado`, `EstadoController`, `EscenariosTrafico` y `ServicioTrafico` (solo textos), las vistas `_Layout` y `Home/Index`, `site.css` y `site.js`; las pruebas `PaginaInicialTests`, `InterseccionBTests`, `AdministracionTests`, `CuentasTests` y `SeguridadTests` (textos e identificadores); el `.slnx` y la documentación.
  - **Nuevos:** `Views/Home/_DibujoInterseccion.cshtml`, `wwwroot/js/mapa.js`, `MapaEnVivoTests` y `docs/mapa-en-vivo.md`.
  - **Borrados:** las tarjetas provisionales de la Fase 6A (`inicio.js`, `TextosEstado` y `_TarjetaInterseccion`), que había creado Claude.
  - Para revisarlo en el navegador se usaron pruebas temporales (base en memoria y emulador) que se borraron después.

### 2026-12-06 — Sesión 5

- Pedido del equipo: «puedes trabajar firmware y base de datos, también continúa con la parte 7B y todo lo que haga falta».
- **Fase 6B** (firmware y simulador, 26 escenarios), **migración `Fase7` y script `03`**, **Fase 7B** (emergencias) y **Fase 7C** (historial, rendimiento y parámetros). 88 pruebas nuevas (324 en total). Revisión en el navegador integrado con un servidor temporal, que se borró.
- **Archivos existentes modificados por Claude:**
  - el firmware `Semaforos_Inteligentes.ino` y el simulador (`Firmware.cs`, `Program.cs` y su README);
  - el protocolo y el registro: `Enumeraciones`, `CodigosProtocolo`, `LectorMensajes`, `EscritorMensajes`, `MensajesControlador`, `EventoFase`, `ConfiguracionEventoFase`, `RegistrosEvento` y `AlmacenEventos`;
  - `MotorInterseccion` (campo `fin` y desempate en marcha), `SimuladorInterseccionB`, `ServicioArduino` (solo pasa el `fin` al registro), `ServicioCoordinacion` (parámetros en marcha) y `ReglasCoordinacion` (dos textos);
  - `Permisos`, `AccionesController`, `HomeController`, `AdministracionController`, `InicioViewModel`, `EscenariosTrafico`, `VistaInterseccion` (un comentario) y `Program.cs`;
  - las vistas `_Layout`, `_ViewImports`, `Home/Index` y `Administracion/Usuarios`, y `site.css` y `mapa.js`;
  - las pruebas `SimuladorMotor`, `MotorInterseccionTests`, `MotorCoordinacionTests`, `ProtocoloTests`, `ReglasCoordinacionTests`, `SeguridadTests`, `InterseccionBTests`, `FabricaAplicacion` y `Ayudas` (un comentario);
  - el `.slnx` y la documentación.
- **Nuevos:**
  - servicios: `HoraLocal`, `ServicioEmergencias`, `ServicioHistorial`, `ServicioRendimiento` y `Graficas`, y `ServicioParametros`;
  - controladores `Emergencias`, `Historial` y `Rendimiento`, con sus modelos y vistas, y la vista `Administracion/Parametros`;
  - `emergencias.js`, `historial.js` y `rendimiento.js`;
  - migración `Fase7` y `03_Fase7.sql`;
  - pruebas `ServicioEmergenciasTests`, `EmergenciasTests`, `ServicioRendimientoTests`, `GraficasTests`, `HistorialTests` y `ParametrosTests`;
  - guías `emergencias.md` e `historial-rendimiento-y-parametros.md`.
- **No se modificaron** `appsettings.json`, los *user secrets* ni la cadena de conexión. El generador reescribió el `01` y se restauró la copia del equipo; el `02` no cambió.

## Cómo continuar en la próxima sesión

1. Anotar los resultados que informe el equipo:
   - script `03` y pruebas de las Fases 7B y 7C;
   - el firmware 6B en la placa (`corr` y `ret` en el estado) y, con los componentes, la prueba 7.10;
   - las pruebas anteriores que siguen pendientes (7A, 6A, `TimeoutException`, P-07 y P-08, emulador y filas `Real`, luces y sensores).
2. **Fase 8 (integración y pruebas):** necesita la confirmación del equipo y la maqueta armada. Entregables: P-01 a P-11 documentadas (escenario, pasos, resultado esperado y obtenido), README general y limitaciones conocidas.
3. Si el equipo pide cambiar alguna propuesta de la 7B o la 7C, o alguna «decisión de detalle», se cambia sin rehacer lo demás.
4. **Para revisar páginas con sesión en el navegador:** crear una prueba temporal con `UseKestrel(5199)` y `StartServer()`, entrar con una cuenta de prueba y borrarla al terminar. Nunca usar el SQL Server del equipo.
   - Para que Rendimiento e Historial tengan datos, la fábrica temporal registra `AlmacenEventosEf` (que guarda en la base en memoria) en lugar del almacén falso, y le da tráfico al emulador y a B.
5. **Colores de gráficas:** el validador de la guía de gráficas se corre con el `node.exe` que trae Visual Studio (`C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe`).
6. **No mover la cadena de conexión** ni tocar `appsettings.json` ni los *user secrets*.
7. Nunca conectarse a la instancia de SQL Server de esta computadora ni abrir COM5:
   - las pruebas usan una base en memoria, y `FabricaAplicacion` deja el puerto vacío;
   - las vistas previas usan `.claude/launch.json`, porque `appsettings.json` ahora tiene la cadena real y el puerto.
8. **Si se regeneran los scripts SQL con `generar-scripts.ps1`:** el script reescribe todos, incluido el `01`. Guardar antes una copia del `01` del equipo y restaurarla si cambia (SHA-256 del `01` del equipo: `91BA7BE2474CDFA79E535BE1C5041EC36E21E6CD2770B99CF8A498F072DEAF77`).
