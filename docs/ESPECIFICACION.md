# Prompt maestro para Claude Code — Sistema de Semáforos Inteligentes (S.I.N.C.E.R.)

## 0. Instrucciones para ti, Claude Code

Vas a desarrollar el **Sistema de Semáforos Inteligentes** del grupo **S.I.N.C.E.R.**, un proyecto integrador universitario (UNPHU, Proyecto Integrador en Software y Base de Datos). No tienes acceso a las conversaciones donde se definió el proyecto: **este documento es tu única fuente de contexto**. Guárdalo en `docs/ESPECIFICACION.md` al empezar.

Reglas generales:

1. **No inventes funcionalidades.** Implementa solo lo que describe este documento. Si algo no está definido, pregunta. Si propones una mejora, pide aprobación antes de implementarla.
2. **Respeta la clasificación de las decisiones.** Lo marcado como **[POR CONFIRMAR]** (resumido en la sección 13) no se implementa como definitivo sin la aprobación del equipo. Puedes dejarlo preparado detrás de una opción de configuración y avisar.
3. **No recuperes diseños descartados** (sección 2.4).
4. **Conserva el trabajo existente.** Antes de crear algo, busca si ya existe. No borres ni sobrescribas archivos del equipo sin preguntar.
5. **Comunicación con el equipo:** escribe en español y dirígete al equipo como "ustedes", sin usar género. Tienen poca experiencia con Arduino y quieren aprender paso a paso, así que explica de forma sencilla qué hiciste y cómo probarlo.
6. Código, comentarios, textos de la interfaz y documentación en **español**. Los nombres en el código pueden ir en español, como en el firmware actual.

---

## 1. Cómo trabajar: por fases

El proyecto es demasiado grande para hacerlo de una sola vez. **Divide el trabajo en fases** (la propuesta está en la sección 11) y avanza una a la vez:

- **Al empezar una sesión:** lee `docs/PROGRESO.md`. Si existe, continúa desde donde quedó. Si no existe, empieza por la Fase 0.
- **Dentro de una fase:** puedes subdividirla en pasos más pequeños si es muy grande. También puedes cambiar el orden de las fases si encuentras una dependencia, explicando por qué.
- **Al terminar cada fase:**
  1. Compila la solución y ejecuta las pruebas automáticas que correspondan.
  2. Actualiza `docs/PROGRESO.md` con lo hecho, lo pendiente, las decisiones tomadas y las preguntas abiertas.
  3. Explica al equipo, en lenguaje sencillo, qué cambió y qué deben probar ellos, sobre todo lo que tú no puedes probar: subir el firmware, el hardware real o ejecutar scripts en SQL Server.
  4. **Detente y espera su confirmación** antes de iniciar la fase siguiente.
- No empieces una fase que dependa de algo **[POR CONFIRMAR]** sin resolverlo antes, salvo que puedas avanzar sin esa parte.
- Haz cambios pequeños y verificables. Es mejor una fase terminada y probada que varias a medias.

---

## 2. Resumen del proyecto

### 2.1 Objetivo

Prototipo académico de gestión semafórica inteligente que:

- detecta vehículos con sensores de presencia en una **maqueta física** de una intersección de 4 vías controlada por un **Arduino Mega 2560**;
- asigna el verde según la demanda, con la lógica **Always-Red**;
- muestra la intersección física en tiempo real en una aplicación web, como **gemelo digital**, junto a una **segunda intersección virtual** con la que se coordina;
- permite el control manual autorizado y las solicitudes de prioridad para vehículos de emergencia;
- registra en una base de datos los cambios de estado, las acciones de los usuarios y la configuración.

Contexto de referencia: el tránsito del Distrito Nacional, Santo Domingo, República Dominicana. No se instala en vías reales.

### 2.2 Principio central: Always-Red

En ausencia de demanda, **todos los semáforos permanecen en rojo**. **Un acceso sin vehículos detectados por sus sensores nunca recibe verde.** Esto rige durante toda la operación, a cualquier hora.

### 2.3 Exclusiones (no implementar)

Cámaras y visión artificial, reconocimiento de matrículas, multas automáticas, análisis estadístico avanzado, predicción del tránsito, modelos de ciencia de datos, integración con DIGESETT, INTRANT o servicios de emergencia reales, GPS o comunicación con vehículos, y validación institucional de unidades de emergencia.

### 2.4 Diseños descartados (no recuperar)

- Dos intersecciones **físicas** con dos juegos de semáforos y 24 sensores. Ahora solo hay una intersección física.
- Servidor en **Python** (Flask + pySerial, `servidor.py`), base de datos **SQLite** y página `panel.html`. Si encuentras esos archivos, no los borres: repórtalos y pregunta qué hacer con ellos.
- La distribución de pines anterior (pines 22 a 45 intercalados: pares para luces e impares para sensores) y la reserva de pines para una segunda intersección física.
- **Visual Studio Code** como entorno de desarrollo.

---

## 3. Arquitectura de las intersecciones

El sistema tiene **una intersección física y dos intersecciones digitales**:

| Intersección | Tipo | Origen de los datos | Comportamiento |
|---|---|---|---|
| **A física** | Maqueta con Arduino | Sensores reales | El Arduino decide y controla las luces. |
| **A digital (gemelo)** | Réplica en la web | Mensajes del Arduino por USB | Representa **fielmente** el estado real de A. No inventa datos. |
| **B virtual** | Solo software | Simulador en el servidor | Intersección independiente, adyacente a A. Sigue las mismas reglas de control, con tráfico simulado. |

Reglas del gemelo digital:

- Muestra solo lo que reporta el Arduino: color de cada semáforo, estado de S1, S2 y S3 por acceso, ocupación, acceso activo, fila de espera, fase, y turnos manuales o de emergencia en curso.
- **No dibuja vehículos inventados en A.** Los sensores solo detectan presencia. En B sí se pueden dibujar vehículos simulados.
- Si se pierde la comunicación con el Arduino, el gemelo debe indicar "sin conexión" o "datos no actualizados". Nunca debe dejar a la vista luces que podrían no ser reales.
- Los datos de B se rotulan siempre como **simulados**, en la interfaz y en la base de datos.

Ubicación: **B está al este de A**, sobre el eje Este–Oeste, unidas por una vía compartida (**PC-06, confirmado el 2026-12-05**). Con esa ubicación:

- Lo que sale de A hacia el este por la vía compartida llega al **acceso Oeste de B**.
- Lo que sale de B hacia el oeste llega al **acceso Este de A**.

La coordinación entre A y B se describe en la sección 7.

---

## 4. Hardware y maqueta

### 4.1 Componentes

- Arduino **Mega 2560**, conectado por USB a la computadora. El USB lleva los datos y la alimentación.
- 4 semáforos (Norte, Sur, Este y Oeste) con LED rojo, amarillo y verde. Si son LED sueltos, cada uno lleva una resistencia de 220 a 330 Ω. Si son módulos de semáforo, ya traen resistencias.
- 12 sensores infrarrojos de presencia, 3 por acceso. Se asumen módulos tipo FC-51 o TCRT5000, con salida en `LOW` al detectar **[POR CONFIRMAR: PC-08]**.
- Protoboard y cables Dupont. No se usan capacitores ni botones.

### 4.2 Sensores por acceso

| Sensor | Ubicación | Función |
|---|---|---|
| S1 | Cerca de la línea de pare (a 3 cm de la intersección en la maqueta) | Presencia junto a la línea de detención |
| S2 | Zona intermedia (9 cm) | Vehículos que se aproximan o acumulación |
| S3 | Zona lejana (15 cm) | Demanda con anticipación |

Cada sensor da una lectura binaria. La combinación produce una **ocupación aproximada de 0 a 3**. El sistema **no cuenta vehículos ni mide velocidades**.

### 4.3 Nueva distribución de pines — CONFIRMADA

Cada vía agrupa sus 3 LED y, justo después, sus 3 sensores:

| Vía | LED rojo | LED amarillo | LED verde | Sensor S1 | Sensor S2 | Sensor S3 |
|---|---:|---:|---:|---:|---:|---:|
| Norte | 4 | 5 | 6 | 7 | 8 | 9 |
| Sur | 10 | 11 | 12 | 13 | 14 | 15 |
| Este | 22 | 23 | 24 | 25 | 26 | 27 |
| Oeste | 28 | 29 | 30 | 31 | 32 | 33 |

Notas técnicas que debes verificar en el firmware **[POR CONFIRMAR: PC-09]**:

- **Pines 0 y 1:** no se usan, porque son la comunicación USB.
- **Pin 13 (S1 Sur):** tiene conectado el LED integrado "L" de la placa. Si el firmware usa `LED_BUILTIN` o el pin 13 para otra cosa (por ejemplo, un indicador de funcionamiento), hay conflicto: elimina ese uso e informa al equipo. Avisa también que el LED "L" se encenderá al ritmo de ese sensor y que parpadea durante el reinicio de la placa. Es normal, pero que lo comprueben en la maqueta.
- **Pines 14 y 15 (S2 y S3 Sur):** son `Serial3` del Mega. Pueden usarse como entradas digitales siempre que el firmware **no use `Serial3`**. Verifícalo.
- Pines libres después del cambio: 2, 3, 16 a 21, 34 a 53 y A0 a A15.

### 4.4 Alimentación

El USB puede quedar cerca de su límite de 500 mA con 12 sensores. Si el Arduino se reinicia solo o los sensores fallan con todo conectado, se usará una fuente de 5 V y 2 A **solo para los sensores**, con su GND unido al GND del Arduino. Nunca se conecta al pin 5V del Arduino mientras el USB esté conectado **[POR CONFIRMAR: PC-10]**. Esto afecta la documentación de cableado, no el código.

### 4.5 Maqueta (contexto)

Cartón de 49.5 × 49.5 cm. Intersección de 4 calles con dos carriles cada una, y se maneja por la derecha. El cableado y la electrónica van debajo, con el cartón elevado 8 a 10 cm. Para el gemelo digital basta con saber que S1 es el sensor más cercano a la intersección y S3 el más lejano.

---

## 5. Firmware del Arduino

### 5.1 Ubicación del archivo — CONFIRMADA

```
<carpeta raíz>/Semaforos_Inteligentes/Semaforos_Inteligentes.ino
```

El Arduino IDE exige que la carpeta y el archivo `.ino` tengan el mismo nombre. En esa carpeta deben estar solo archivos del firmware (`.ino`, `.h`, `.cpp`), porque el IDE compila todo lo que encuentra ahí.

Antes de tocar nada, **busca firmware existente** en toda la carpeta raíz (todos los `*.ino`). Una versión anterior se llamaba `semaforo_inteligente/semaforo_inteligente.ino`.

- Si existe con el nombre nuevo, trabaja sobre ese archivo.
- Si existe con el nombre anterior, propón migrarlo a la carpeta nueva y pregunta qué hacer con la copia vieja.
- Si no existe ninguno, crea la carpeta y el archivo desde cero con esta especificación.

El equipo compila y sube el firmware con el **Arduino IDE**. Si en el equipo está instalado `arduino-cli`, puedes usarlo para verificar que compile para `arduino:avr:mega`. Si no, pide al equipo que use el botón "Verificar" del IDE.

### 5.2 Tarea concreta de la Fase 1: adaptar los pines

1. Lee el archivo completo y localiza las tablas de pines (en la versión anterior eran `PIN_LUZ[acceso][color]` y `PIN_SENSOR[acceso][sensor]`, en el orden de accesos N, S, E, O).
2. Comprueba el orden interno de los colores (rojo, amarillo, verde) y de los sensores (S1, S2, S3) antes de reemplazar valores.
3. Cambia **solo** la asignación de pines y los comentarios relacionados. **Conserva la organización y la lógica.** Valores esperados (adáptalos a la declaración que ya use el archivo):
   ```
   Accesos: N, S, E, O  ·  Colores: rojo, amarillo, verde  ·  Sensores: S1, S2, S3
   PIN_LUZ    → {4, 5, 6},  {10, 11, 12},  {22, 23, 24},  {28, 29, 30}
   PIN_SENSOR → {7, 8, 9},  {13, 14, 15},  {25, 26, 27},  {31, 32, 33}
   ```
4. Revisa los puntos del apartado 4.3 (pin 13, `Serial3` y pines 0 y 1).
5. Actualiza el comentario de cabecera y crea `docs/guia-pines-y-cableado.md` con la tabla nueva y el orden de armado: subir el código sin nada conectado, probar con `?` en el Monitor Serie, conectar un semáforo y pulsar RESET para ver la prueba de luces, luego los demás semáforos, y después los sensores acceso por acceso.

### 5.3 Lógica de control que el firmware debe cumplir (y que ya implementa la versión anterior)

- **Lectura de sensores** cada 50 ms, con **antirrebote**: un sensor cambia de estado solo tras 3 lecturas iguales seguidas. Usa `INPUT_PULLUP` cuando el sensor es activo en bajo, de modo que un sensor desconectado se lea como "sin vehículo". Constante configurable: `SENSOR_ACTIVO_EN_BAJO`.
- **Fila de espera:** cuando un acceso detecta presencia, entra en la fila. Los accesos se atienden en el orden de la fila. El orden **Norte → Sur → Este → Oeste** solo resuelve empates. Un acceso recién atendido debe volver a pedir paso y no puede adelantarse a los que ya esperan.
- **Verde:** dura un mínimo y se **extiende** mientras siga habiendo detección. Termina si pasan 2 s sin detección o al llegar al máximo.
- **Transición segura:** nunca de verde a rojo directo. Siempre verde → amarillo → **despeje** (todo en rojo) → siguiente acceso. **Nunca dos accesos incompatibles en verde a la vez**, sin importar quién origine la orden.
- **Reposo:** si no queda nadie en la fila, todo en rojo.
- **Prueba de luces al iniciar:** enciende cada luz una por una para comprobar el cableado. Constante configurable.
- **Sin `delay()` en `loop()`:** todo se hace con `millis()`, para leer sensores y comandos al mismo tiempo.
- **Autonomía:** el Arduino funciona aunque la computadora esté desconectada. La web supervisa y solicita, pero **el Arduino tiene la última palabra sobre la seguridad**.

### 5.4 Tiempos actuales (parámetros de simulación, no de vías reales)

| Parámetro | Código en el protocolo | Valor |
|---|---|---|
| Verde mínimo | `VMIN` | 6 s |
| Fin por falta de detección (extensión) | `EXT` | 2 s |
| Verde máximo | `VMAX` | 20 s |
| Amarillo | `AMA` | 3 s (el firmware no acepta menos de 2 s) |
| Despeje (todo en rojo) | `DES` | 1 s |
| Turno manual | `MAN` | 8 s |
| Verde de emergencia | `EMG` | 10 s |
| Mínimo entre órdenes manuales | — (constante) | 5 s |
| Envío del estado completo | — (constante) | cada 1 s |

Los tiempos se guardan en RAM: **al reiniciarse, el Arduino vuelve a sus valores por defecto**. El servidor debe tenerlo en cuenta (sección 6.3).

### 5.5 Protocolo serial (115200 baudios, una línea por mensaje, terminada en salto de línea)

**Comandos que recibe el Arduino:**

| Comando | Efecto |
|---|---|
| `?` | Envía el estado en ese momento |
| `K` | Envía la configuración de tiempos |
| `M,<acceso>` | Turno manual para el acceso (`N`, `S`, `E` u `O`). Respeta el verde mínimo del acceso actual y el mínimo de 5 s entre órdenes manuales |
| `E,<acceso>` | Emergencia: el verde actual pasa a amarillo y despeje, y luego el acceso pedido recibe verde durante `EMG` |
| `C` | Cancela la emergencia |
| `T,<PARAM>,<ms>` | Cambia un tiempo: `VMIN`, `VMAX`, `EXT`, `AMA`, `DES`, `MAN` o `EMG` |
| `X,<c>,<r>` | Coordinación A–B (desde la Fase 6B): pide el corredor Este–Oeste o retiene accesos (sección 5.6) |

**Mensajes que envía el Arduino (JSON de una línea):**

- `inicio`: al arrancar. Ejemplo: `{"tipo":"inicio","msg":"Semaforo listo"}`.
- `estado`: cada segundo. Ejemplo:
  ```json
  {"tipo":"estado","ms":12000,"fase":"VERDE","activo":"N","turno":"NORMAL","t":3200,
   "luces":"VRRR","sensores":["100","000","000","000"],"ocup":[1,0,0,0],
   "fila":"SE","emerg":"-","manual":"-"}
  ```
  `luces` sigue el orden N, S, E, O (`V` verde, `A` amarillo, `R` rojo). Cada cadena de `sensores` sigue el orden S1, S2, S3. `ms` son milisegundos desde el arranque del Arduino.
- `fase`: `{"tipo":"fase","ms":…,"fase":…,"activo":…,"turno":…}`. Desde la Fase 6B, cada `AMARILLO` agrega `"fin"`: por qué terminó el verde (sección 5.6).
- `luz`: `{"tipo":"luz","ms":…,"acceso":"N","de":"V","a":"A"}`.
- `sensor`: `{"tipo":"sensor","ms":…,"acceso":"N","sensor":1,"valor":1}`.
- `resp`: respuesta a un comando, con `cmd`, `ok` y un mensaje.
- `config`: los tiempos vigentes.

Toma los nombres exactos de fases y turnos del firmware existente. Si cambias o amplías el protocolo, actualiza esta especificación y el código del servidor al mismo tiempo.

### 5.6 Detalles del protocolo y de la lógica definidos en la Fase 1

> Agregado el 2026-11-28 al escribir el firmware desde cero, porque no existía la versión anterior. El equipo confirmó los nombres de fases y turnos (F0-3) y el comportamiento sin demanda (F0-4, que incluye PC-03); ver `docs/PROGRESO.md`. El motor en C# (sección 6.4) debe seguir estas mismas reglas.

**Nombres**
- Fases: `REPOSO` (todo en rojo, nadie espera), `VERDE`, `AMARILLO` y `DESPEJE` (todo en rojo durante `DES`).
- Turnos: `NORMAL`, `MANUAL` y `EMERGENCIA`. Desde la Fase 6, también `CORREDOR` (ver «Coordinación A–B» al final de esta sección).

**Arranque**
- Prueba de luces → todo en rojo → mensaje `inicio` → fase `DESPEJE` durante `DES` → funcionamiento normal.
- Lo que llega por el puerto antes de `inicio` se descarta.

**Formato de los mensajes**
- Cada mensaje termina solo con `\n`.
- `activo`: acceso en `VERDE` o `AMARILLO`; `"-"` en `DESPEJE` y `REPOSO`, y en el turno `CORREDOR` (Este y Oeste a la vez).
- `turno`: durante `AMARILLO` conserva el turno del verde que termina; en `DESPEJE` y `REPOSO` es `NORMAL`.
- `t`: milisegundos desde que empezó la fase actual. También vuelve a 0 cuando un verde cambia de turno.
- `ocup`: cantidad de sensores del acceso que detectan (0 a 3).
- `fila`: letras de los accesos que esperan, en orden; `""` si está vacía.
- `emerg` y `manual`: acceso con emergencia o turno manual pendiente o en verde; `"-"` si no hay. Se borran cuando ese verde pasa a amarillo.
- `fase`: se envía cada vez que cambian la fase, el acceso activo o el turno.
- `luz`: se envía en cada cambio de color durante la operación (no en la prueba de luces ni al arrancar).
- `resp`: `{"tipo":"resp","cmd":"M,N","ok":true,"msg":"..."}`. Se envía para `M`, `E`, `C`, `T` y para los comandos desconocidos o de más de 24 caracteres. `?` responde con `estado` y `K` con `config`.
- `config`: `{"tipo":"config","VMIN":6000,"VMAX":20000,"EXT":2000,"AMA":3000,"DES":1000,"MAN":8000,"EMG":10000}` (milisegundos).
- Los comandos aceptan minúsculas e ignoran los espacios.

**Demanda y fila**
- Un acceso tiene demanda si al menos uno de sus tres sensores detecta.
- Un acceso con demanda entra al final de la fila, y sale de ella si se queda sin demanda.
- El acceso en verde no está en la fila. Si sigue con demanda, vuelve a entrar al final durante su amarillo.
- El orden N → S → E → O solo decide entre accesos que empiezan a pedir paso en la misma lectura de sensores.

**Fin del verde**
- Turno normal: termina al llegar a `VMAX`, o después de `VMIN` si pasan `EXT` ms sin detección. Si hay un turno manual pendiente para otro acceso, termina al cumplir `VMIN`.
- Turno manual: dura `MAN`. Turno de emergencia: dura `EMG`.
- Si llega una emergencia para otro acceso, el verde termina enseguida (siempre con amarillo y despeje).
- Después del despeje, la prioridad es: emergencia pendiente, turno manual pendiente y primer acceso de la fila. Si no hay nadie, `REPOSO`.

**Comandos**
- `M,<acceso>` se rechaza si hay una emergencia, si ya hay un turno manual pendiente o en verde, si no pasaron 5 s desde la última orden manual aceptada, o si el acceso no tiene demanda (F0-4 / PC-03). Si el acceso ya está en verde, ese verde pasa a ser el turno manual, contado desde la orden. Si el acceso pierde la demanda antes de recibir el verde, el turno manual se descarta.
- `E,<acceso>` se atiende aunque el acceso no tenga demanda (F0-4). Se atiende una emergencia a la vez: otra emergencia para otro acceso se rechaza, y repetir la misma responde `"ok":true`. Descarta un turno manual que todavía esperaba. Si el acceso ya está en verde, ese verde pasa a ser el de emergencia.
- `C` responde `"ok":false` si no hay emergencia. Si la emergencia todavía no tenía verde, se descarta; si ya lo tenía, ese verde pasa a amarillo enseguida.
- `T,<PARAM>,<ms>` acepta solo dígitos (hasta 6) dentro de estos límites, y `VMIN` no puede quedar mayor que `VMAX`. El límite de `AMA` viene de la sección 5.4; los demás están pendientes de confirmar (F0-9).

| Parámetro | Mínimo (ms) | Máximo (ms) |
|---|---:|---:|
| `VMIN` | 1000 | 60000 |
| `VMAX` | 1000 | 120000 |
| `EXT` | 500 | 10000 |
| `AMA` | 2000 | 10000 |
| `DES` | 500 | 10000 |
| `MAN` | 1000 | 60000 |
| `EMG` | 1000 | 60000 |

**Seguridad en el firmware:** todos los cambios de color pasan por una sola función (`cambiarColor`), que se niega a dar verde si algún semáforo no está en rojo, a dar amarillo si no venía de verde y a pasar de verde a rojo.

**Coordinación A–B (agregado el 2026-12-06, Fase 6)**

> El motor en C# (la intersección B y el emulador de A) lo tiene desde la Fase 6A, y el firmware desde la Fase 6B (2026-12-06), con estas mismas reglas. El firmware 6B está comprobado en simulación (26 escenarios); falta probarlo en la maqueta. Las decisiones están en la sección 7.2.

- **Turno `CORREDOR`:** Este y Oeste en verde a la vez (PC-01). Durante su verde y su amarillo, `activo` es `"-"`.
- **Comando `X,<c>,<r>`:**
  - `c` es `1` para pedir el corredor y `0` para no pedirlo;
  - `r` son los accesos retenidos (`-` = ninguno). Por ejemplo, `X,1,-` o `X,0,O`.
  - Responde con `resp`: `"ok":true,"msg":"Coordinacion aplicada"`.
  - Se rechaza con otro formato (`"Formato: X,<0|1>,<-|accesos>"`) y si se pide el corredor junto con retenciones (`"El corredor no se combina con retenciones"`).
  - Cada `X` vale 3000 ms. Si no llega otro, el controlador vuelve solo al modo normal, sin corredor ni retenciones. El servidor lo repite cada segundo.
- **`estado`** agrega al final `"corr":0|1` (corredor pedido) y `"ret":"<accesos>"` (retenidos). Si un controlador no envía esos campos, no acepta `X`: es el caso de un firmware anterior a la Fase 6B, y entonces el servidor aplica la coordinación solo en B.
- **Con el corredor pedido:**
  - un verde normal de Norte o Sur termina al cumplir `VMIN`, si Este u Oeste tienen demanda;
  - un verde normal de Este u Oeste pasa a ser el del corredor sin cortarse;
  - un verde manual o de emergencia termina normalmente.
  - Después del despeje, la prioridad es: emergencia, corredor (si Este u Oeste tienen demanda), turno manual y fila.
- **En el verde del corredor:**
  - Este y Oeste reciben verde solo con demanda (Always-Red), y se suman apenas la tienen.
  - Termina con amarillo y despeje: enseguida si llega una emergencia; después de `VMIN` si ya no se pide el corredor o si Este y Oeste pasan `EXT` sin detección.
- **`M`** se rechaza con el corredor pedido o activo (`"Corredor Este-Oeste activo"`) y para un acceso retenido (`"Acceso <X> retenido por coordinacion"`).
- **Un acceso retenido:**
  - no recibe verde normal ni manual;
  - conserva su lugar en la fila, y se elige el primero que no está retenido;
  - la emergencia se atiende aunque esté retenido;
  - un verde que ya estaba en curso no se corta.
- **`cambiarColor`** tiene una sola excepción: durante el verde del corredor, Este puede ponerse en verde con Oeste en verde (y al revés), siempre con Norte y Sur en rojo.

**Motivo del fin del verde (agregado el 2026-12-06, F0-10, Fase 6B)**

Cada mensaje `fase` de un `AMARILLO` agrega al final `"fin"`, con el motivo por el que terminó el verde. Las demás fases no lo traen. Ejemplo:

```json
{"tipo":"fase","ms":16150,"fase":"AMARILLO","activo":"N","turno":"NORMAL","fin":"SIN_DEMANDA"}
```

| `fin` | Cuándo |
|---|---|
| `SIN_DEMANDA` | Pasaron `EXT` ms sin detección después de `VMIN` (también en el corredor) |
| `MAXIMO` | Llegó a `VMAX` |
| `MANUAL` | Lo cortó un turno manual pedido para otro acceso, o terminó el turno manual |
| `EMERGENCIA` | Lo cortó una emergencia, o terminó o se canceló (`C`) el verde de emergencia |
| `COORDINACION` | Lo cortó el corredor (un verde de Norte o Sur al cumplir `VMIN`), o el servidor dejó de pedir el corredor |

El servidor lo guarda en `EventosFase.MotivoFin` y lo usa en Rendimiento («cómo terminó cada verde»). Con un firmware anterior a la 6B, esos verdes aparecen como «sin dato».

---

## 6. Arquitectura de software y comunicación serial

### 6.1 Stack — CONFIRMADO

- **IDE:** Visual Studio Community, con una única solución `.sln` dentro de la carpeta raíz. La solución debe abrir, compilar y ejecutarse con F5 en Visual Studio Community. Puedes usar la CLI `dotnet` para crear proyectos o compilar, pero no agregues configuración de VS Code (`.vscode/`).
- **Lenguaje y framework:** C#, **ASP.NET Core MVC**. Usa la versión LTS de .NET que el equipo tenga instalada (compruébalo con `dotnet --list-sdks` y pregunta si hay dudas) **[POR CONFIRMAR: PC-18]**.
- **Datos:** **Entity Framework Core** con **SQL Server**.
- **Comunicación con el Arduino:** `System.IO.Ports` (paquete NuGet `System.IO.Ports`) dentro del mismo proceso ASP.NET Core, mediante un servicio en segundo plano. **No hay servidor Python ni ningún intermediario.**
- **Frontend:** vistas Razor, HTML, CSS y JavaScript. Bootstrap es opcional porque ya viene en la plantilla MVC.

### 6.2 Viabilidad: sí es viable

Un proceso ASP.NET Core en Windows puede abrir el puerto COM del Arduino con `SerialPort`, leer sus líneas y escribirle comandos mientras atiende peticiones web. Así deben relacionarse los componentes:

```
 Navegador (vistas MVC + JS)
     │  HTTP: consulta periódica del estado (~1 s) y POST de órdenes
     ▼
 ASP.NET Core MVC ─────────────────────────────────────────────────────────────
  Controladores ──► Servicios de aplicación (permisos, reglas, registro)
                         │                    │                     │
                         ▼                    ▼                     ▼
              Servicio Arduino        Simulador de B          Coordinación A–B
              (singleton + servicio   (servicio en            (lee A y B, decide
               en segundo plano,       segundo plano)          corredor y retenciones)
               dueño del SerialPort)        │
                         │                    └────► Estado en memoria A y B (singleton)
                         │                                      │
                         ▼                                      ▼
                 Puerto COM (USB)                  Registro de eventos ──► EF Core ──► SQL Server
                         │                                                   (instancia externa)
                         ▼
                 Arduino Mega 2560 ──► LED y sensores de la maqueta
```

**Flujo de datos (Arduino → web):** el Arduino envía líneas JSON. El servicio serial las lee y las interpreta según `tipo`. Luego actualiza el **estado en memoria de A** (que alimenta el gemelo) y encola los **eventos persistentes** (cambios de luz, de sensor, de fase y respuestas) para guardarlos en la base de datos. El navegador consulta el estado actual con una petición periódica.

**Flujo de órdenes (web → Arduino):** el usuario envía una orden. El controlador verifica la sesión y el perfil en el servidor, valida las reglas de negocio y registra la solicitud. Después, el servicio serial **construye el comando** (por ejemplo, `M,N`), lo escribe en el puerto y espera el `resp` del Arduino con un tiempo límite. El resultado se registra y se devuelve al navegador. Si la orden es para B, va al simulador en lugar del puerto serial.

### 6.3 Consideraciones técnicas obligatorias

1. **Un solo dueño del puerto.** Solo el servicio serial (singleton) abre el puerto. Los controladores nunca lo abren directamente. Las escrituras se serializan, por ejemplo con `SemaphoreSlim`, para que dos órdenes no se mezclen.
2. **Un programa a la vez.** El Monitor Serie del Arduino IDE debe estar cerrado mientras la aplicación corre. Para subir firmware hay que detener la aplicación, porque mantiene el puerto abierto. Documéntalo.
3. **Reinicio al abrir el puerto.** El Mega puede reiniciarse cuando se abre el puerto (auto-reset por DTR). El servicio debe esperar el mensaje `inicio` o el primer `estado` antes de enviar comandos, y no asumir un estado previo.
4. **Parámetros tras un reinicio.** Como el Arduino vuelve a sus tiempos por defecto, propón reenviar los parámetros guardados en la base de datos con `T,…` después de recibir `inicio`, y verificarlos con `K` **[POR CONFIRMAR: PC-15]**.
5. **Lectura robusta.** Usa un bucle de lectura dedicado (`ReadLine` con tiempo límite, o lectura asíncrona del `BaseStream`), a 115200 baudios, con `\n` como separador. Descarta y registra en el log las líneas incompletas o con JSON inválido sin detener el servicio. Interpreta el JSON con `System.Text.Json`.
6. **Reconexión.** Si el USB se desconecta, marca A como "sin conexión" e intenta reconectar periódicamente. El nombre del puerto (por ejemplo `COM3`) y los baudios van en `appsettings.json` **[POR CONFIRMAR: PC-19]**.
7. **Base de datos desde servicios en segundo plano.** El `DbContext` es *scoped*: crea un ámbito con `IServiceScopeFactory`. No guardes el `estado` de cada segundo, que vive en memoria. Guarda los eventos (cambios), preferiblemente con una cola, por ejemplo un `Channel<T>`, y un escritor en segundo plano.
8. **Hora.** El campo `ms` del Arduino es relativo a su arranque. El servidor sella cada evento con su propio reloj al recibirlo. Guarda en UTC y muestra la hora de Santo Domingo (UTC−4).
9. **Hospedaje durante el desarrollo.** Ejecuta con el perfil de Kestrel (el perfil con el nombre del proyecto en `launchSettings.json`), no con IIS Express. Con IIS Express o IIS, la aplicación arranca recién con la primera petición, y IIS además puede reciclar el proceso, lo que cerraría el puerto serial.
10. **Actualización en el navegador.** Consulta periódica de un endpoint JSON aproximadamente cada segundo. SignalR, que ya viene incluido en ASP.NET Core, es una alternativa opcional **[POR CONFIRMAR: PC-13]**.
11. **Dos filtros de seguridad independientes.** El servidor valida permisos y reglas. El Arduino valida la seguridad de las luces. El servidor **nunca** reenvía texto del usuario al puerto: construye cada comando a partir de valores validados (intersección `A` o `B`, acceso `N`, `S`, `E` u `O`, parámetro de una lista cerrada y valor numérico dentro de un rango).

### 6.4 Motor de control en C# y emulador del Arduino

- Implementa en C# un **motor de intersección** con las mismas reglas del firmware (sección 5.3): Always-Red, fila, desempate, extensión, transiciones seguras, turno manual y emergencia. Debe producir el mismo formato de `estado` que el Arduino, para que la interfaz trate A y B igual.
- Ese motor se usa para **B** (siempre) y para un **emulador de A** que permite desarrollar y probar sin la maqueta. El emulador debe hablar el mismo protocolo que el Arduino.
- El emulador se activa solo por configuración. Mientras esté activo, la interfaz debe mostrar un aviso visible de que A está **emulada**, y sus datos se marcan como simulados en la base de datos. **Nunca se mezclan datos emulados con datos reales en el gemelo.** El emulador es una herramienta de desarrollo **[POR CONFIRMAR: PC-16]**.
- Cubre el motor con pruebas automáticas: nunca dos verdes incompatibles, nunca verde sin amarillo y despeje previos, nunca verde a un acceso sin demanda (salvo las excepciones que se confirmen para manual y emergencia), y orden correcto de la fila.

---

## 7. Intersección B y coordinación A–B

### 7.1 Intersección B (virtual)

- Cuatro accesos (N, S, E, O) con semáforo y sensores S1 a S3 **simulados**, y las mismas reglas y tiempos que A.
- Tráfico **generado por software**: vehículos que llegan, activan los sensores simulados, esperan y cruzan.
- Acepta turnos manuales y solicitudes de emergencia igual que A. El simulador las aplica en lugar del Arduino.
- El prototipo de interfaz ya incluye escenarios de prueba: tránsito normal, sin vehículos, solicitudes simultáneas, congestión Este–Oeste, vía receptora llena y ambulancia. En la maqueta, los escenarios de A se reproducen físicamente con los carritos. Falta definir quién puede cambiar el escenario o la intensidad del tráfico de B **[POR CONFIRMAR: PC-07]**.
  - **PC-07, confirmado el 2026-12-05:** solo el administrador y el operador cambian el tráfico, el orden y los semáforos de B. El visualizador solo mira.
  - Fase 6A: los escenarios están implementados, salvo «ambulancia», que llega con las emergencias (Fase 7) porque crear una emergencia exige su propio permiso (PC-04). Con el emulador activo, los escenarios también se pueden aplicar a A.

### 7.2 Coordinación (lógica del servidor)

Idea confirmada: **si una vía que pasa por las dos intersecciones tiene mucho tránsito, ambas le dan verde de forma continua para maximizar el flujo.** No sirve que una intersección dé verde si la siguiente está en rojo y taponada. Además, se evita liberar vehículos hacia un tramo saturado.

**Regla 1 — Corredor prioritario (eje Este–Oeste):**
- Se activa cuando hay tránsito denso en Este–Oeste en A **y** en B. Mientras dura, ambas intersecciones mantienen el verde en ese eje.
- **[POR CONFIRMAR: PC-01]** En el prototipo, el corredor da verde a **Este y Oeste a la vez**, solo para seguir recto. El firmware actual atiende **un acceso por turno**, así que habría que adaptarlo.
- **[POR CONFIRMAR: PC-02]** Duración máxima de 30 s si Norte o Sur están esperando, para que no se queden sin paso.
- **[POR DEFINIR]** El umbral de "tránsito denso" no está definido. Propón un criterio configurable basado en la ocupación de 0 a 3 y pide aprobación.
- Siempre se respetan Always-Red y las transiciones seguras.
- **Confirmado el 2026-12-05 y el 2026-12-06:**
  - **Tránsito denso:** los 6 sensores de un sentido llenos 4 s seguidos. Hacia el este son el Oeste de A y el Oeste de B; hacia el oeste, el Este de B y el Este de A. El corredor tiene prioridad sobre los demás cambios.
  - **PC-01:** sí, Este y Oeste en verde a la vez. Un acceso sin vehículos espera en rojo y se suma apenas llega uno (Always-Red).
  - **Fin del corredor:** cuando Este y Oeste quedan sin vehículos en A y en B (después del verde mínimo).
  - **PC-02:** dura como máximo 35 s si esperan vehículos en Norte o Sur. Si se corta por ese máximo, no vuelve hasta que esos accesos reciban verde. Sin nadie en Norte ni Sur, sigue.
  - Una emergencia en A o en B corta el corredor enseguida. Los turnos manuales se rechazan mientras dura; uno que ya estaba en verde termina normalmente.

**Regla 2 — Protección de la vía receptora** **[POR CONFIRMAR: PC-05]**:
- Si el acceso Oeste de B (que recibe lo que sale de A hacia el este) está saturado, A no libera su acceso Oeste hasta que mejore.
- Si el acceso Este de A (que recibe lo que sale de B hacia el oeste) está saturado, B no libera su acceso Este.
- Falta definir el criterio de saturación y un tiempo máximo de retención para que un acceso no espere indefinidamente.
- **PC-05, confirmado el 2026-12-05 y el 2026-12-06:**
  - **Saturada (llena):** los 3 sensores activos 3 s seguidos.
  - **Retención:** el acceso retenido no recibe verde y conserva su lugar en la fila; espera como máximo 20 s con vehículos. Después se libera aunque la vía siga llena, y no se vuelve a retener hasta recibir su verde. Contando amarillo y despeje, son unos 25 s en rojo.
  - **Sin retención:** con el corredor activo, ni si el acceso que alimenta también está lleno. En ese caso el sentido tiene sus 6 sensores llenos y lo resuelve el corredor.

**Fase 6A (2026-12-06):** el servidor aplica estas reglas en B y, con el emulador, en A. Con un firmware anterior a la 6B, el corredor y la retención del Este de B se aplican solo en B. El protocolo de la extensión está en la sección 5.6.

**Aplicación en A (física), Fase 6B (2026-12-06):** el firmware acepta el comando `X` (sección 5.6), con las condiciones que se pidieron para la extensión:
- el Arduino sigue validando la seguridad (`cambiarColor`);
- si deja de recibir la confirmación de coordinación durante 3 s, vuelve solo al modo normal;
- la Fase 1 **no** incluía estos cambios.

Está comprobado en simulación; falta la prueba en la maqueta, con los componentes conectados.

Cada activación o desactivación del corredor y cada retención se registra como evento de tipo "coordinación".

---

## 8. Aplicación web

### 8.1 Perfiles y permisos (validados SIEMPRE en el servidor)

| Perfil | Permisos |
|---|---|
| **Visualizador** | Consulta el mapa, los estados y la información autorizada. No hace cambios. |
| **Operador** | Consulta y solicita turnos manuales, dentro de las restricciones. |
| **Administrador** | Todo lo del operador. Además administra cuentas, asigna perfiles y permisos, y configura parámetros. |
| **Solicitante de emergencia** | Consulta lo necesario y solicita prioridad para una intersección y un acceso. No controla los semáforos en general. |

Ocultar botones en la interfaz no basta: cada acción del servidor comprueba el perfil. Un usuario sin permiso no puede ejecutar una acción enviando la petición directamente.

Pantallas visibles por perfil, según el prototipo:

| Pantalla | Administrador | Operador | Visualizador | Solicitante de emergencia |
|---|:-:|:-:|:-:|:-:|
| Mapa en vivo | ✓ | ✓ | ✓ | ✓ |
| Emergencias | ✓ | ✓ | — | ✓ |
| Rendimiento | ✓ | ✓ | ✓ | — |
| Historial | ✓ | ✓ | ✓ | — |
| Administración | ✓ | — | — | — |

Acciones, según el prototipo: el **turno manual** lo pueden pedir el administrador y el operador. **Crear solicitudes de emergencia** lo pueden hacer el administrador y el solicitante. **Rechazar emergencias** lo pueden hacer el administrador y el operador (PC-04, resuelto el 2026-12-05). **Cancelar una solicitud** lo pueden hacer quien la creó y el administrador (7B-3, 2026-12-06).

### 8.2 Autenticación

- Inicio de sesión con usuario y contraseña. Las contraseñas **nunca** se guardan en texto plano: se usa un hash de contraseñas.
- Las cuentas pueden estar habilitadas o deshabilitadas. Una cuenta deshabilitada no puede entrar.
- Propuesta: autenticación por cookies con tabla propia de usuarios y `PasswordHasher<T>` de ASP.NET Core, o ASP.NET Core Identity. Presenta las dos opciones y deja que el equipo elija **[POR CONFIRMAR: PC-11]**.
- Falta definir cómo se crea el primer administrador: por ejemplo, al iniciar la aplicación desde la configuración local (*user secrets*), o con un script SQL aparte. Nunca con una contraseña dentro del repositorio **[POR CONFIRMAR: PC-12]**.
- Protege los formularios POST con tokens antifalsificación y valida todas las entradas.

### 8.3 Pantallas

Estilo visual: el de una sala de control de tránsito, inspirado en sistemas reales. Diseño adaptable a computadora y celular, con tema claro y oscuro. Los colores rojo, amarillo y verde se reservan para los estados de los semáforos. Si en `docs/referencias/` hay un HTML del prototipo, úsalo como referencia visual y de comportamiento, pero **no** uses su simulación para la intersección A real.

1. **Inicio de sesión.** Credenciales. El perfil determina qué ve cada usuario.
2. **Mapa en vivo.** Vista esquemática (SVG) de A y B unidas por la vía compartida. Muestra:
   - color de cada semáforo, estado de S1 a S3 por acceso, ocupación, acceso activo, fila, fase y turno en curso;
   - estado de la coordinación (corredor activo o accesos retenidos);
   - estado de la conexión con el Arduino;
   - un diagrama de tiempos con la historia reciente de las luces por acceso;
   - vehículos simulados solo en B;
   - para operador y administrador, el panel de **turno manual**: intersección, acceso y motivo.
3. **Emergencias.** Formulario con intersección, acceso, tipo de vehículo (ambulancia, bomberos o policía) y descripción breve. Lista de solicitudes con su estado y tiempos, y acciones de cancelar o rechazar según el perfil.
4. **Rendimiento (dashboard).** Métricas **descriptivas** a partir de los eventos registrados, sin estadística avanzada ni predicciones:
   - indicadores: activaciones de sensores, turnos de verde, espera media hasta el verde y emergencias atendidas con el tiempo hasta su verde;
   - gráficas: demanda por acceso (mapa de calor por intervalos o por hora), **cómo terminó cada verde** (sin más demanda, llegó al máximo, orden manual o coordinación), y espera media por acceso comparando A y B;
   - periodo seleccionable (sesión o día), opción de ver los datos en tabla y selección de intersección.
   
   Aclara en la pantalla que se cuentan **activaciones de sensores**, no vehículos exactos.

   **Fase 7C (7C-3, 2026-12-06):** «sesión» es desde que arrancó la aplicación; «día» es un día elegido, en hora de Santo Domingo. Se puede ver A, B o las dos.
5. **Historial.** Tabla con hora, intersección, evento, usuario y resultado. Filtros por tipo (cambios de señal, acciones manuales, emergencias, coordinación, configuración y sesiones) y por intersección (A, B o ambas). Opción de copiar los datos como CSV, como en el prototipo. **Fase 7C:** también se elige el día (hora de Santo Domingo) y se muestran como máximo los 500 eventos más recientes; el CSV también se puede descargar.
6. **Administración (solo administrador).**
   - Usuarios: crear, modificar, habilitar, deshabilitar, eliminar y asignar perfil.
   - Parámetros del controlador en segundos (sección 5.4), con validación de rangos.
   - Orden de desempate (N → S → E → O por defecto).
   - Tabla de permisos por perfil.
   
   Todo cambio queda registrado con el usuario responsable. Cambiar el orden de desempate en A requiere un comando que el firmware no tiene **[POR CONFIRMAR: PC-14]**. **Fase 7C (7C-2, 2026-12-06):** los parámetros se editan en segundos, con sus límites; los tiempos se envían enseguida a A (`T`) y a B, la coordinación los usa sin reiniciar y el desempate cambia solo B.

### 8.4 Reglas del control manual

1. Nunca de verde a rojo directo. Nunca verdes incompatibles. Esto lo garantiza el controlador, sea el Arduino o el motor de B.
2. Mínimo de 5 s entre órdenes manuales (configurable).
3. Duración definida (8 s). Al terminar, vuelve el control automático si las condiciones de seguridad lo permiten.
4. Se registran el usuario, el momento, la intersección, el acceso pedido, el estado previo y el resultado.
5. Se pide un **motivo** (el prototipo lo exige).
6. "Revertir" significa pedir una nueva configuración válida, no restaurar los colores anteriores de golpe.
7. **[POR CONFIRMAR: PC-03]** El turno manual se rechaza si el acceso no tiene vehículos detectados (Always-Red). Verifica cómo se comporta el firmware actual en este caso e informa al equipo.

### 8.5 Solicitudes de emergencia

- Estados: **pendiente, atendida, rechazada y cancelada**. Se registran la hora de recepción, la acción ejecutada y los tiempos de atención.
- El controlador aplica una **transición segura** (amarillo y despeje) antes de dar el verde de emergencia (10 s). Nunca cambia de inmediato de rojo a verde ni habilita movimientos incompatibles.
- Para A se usan `E,<acceso>` y `C`. Para B, el simulador.
- Limitación documentada: el sistema no verifica que el vehículo exista ni que la emergencia sea real.
- **Reglas de la Fase 7B (propuestas 7B-1 a 7B-4, aceptadas el 2026-12-06):**
  - **7B-1:** la solicitud se envía al controlador enseguida, sin esperar aprobación. Queda «pendiente» hasta que su acceso recibe el verde de emergencia; entonces pasa a «atendida» y se anota la hora del verde. Al terminar ese verde se anota la hora de cierre. Cada intersección atiende una a la vez: las demás esperan su turno en el servidor. Si no hay conexión o el controlador la pierde (por ejemplo, se reinició), el servidor la vuelve a enviar.
  - **7B-2:** la rechazan el administrador y el operador, solo mientras está pendiente. Si ya se había enviado, se envía `C`.
  - **7B-3:** la cancelan quien la creó y el administrador, mientras está pendiente o en verde (con `C`; un verde de emergencia pasa a amarillo enseguida).
  - **7B-4:** el escenario «Ambulancia» del tráfico de B crea una solicitud real en un acceso de B elegido al azar, a nombre de quien lo elige. Solo lo usa el administrador.
  - Si la aplicación se reinicia, las solicitudes que quedaron abiertas se cierran solas (como canceladas por el sistema): no se reenvían fuera de tiempo.

---

## 9. Base de datos

### 9.1 Responsabilidades — CONFIRMADAS

- SQL Server se administra en **otro entorno**. **No te conectes a esa instancia ni la administres.** No ejecutes `Update-Database` ni `dotnet ef database update`.
- Tú desarrollas las **entidades**, el **`DbContext`**, las configuraciones (Fluent API), las **migraciones** y los **scripts SQL** que el equipo ejecutará a mano.
- Genera scripts **idempotentes** con `dotnet ef migrations script --idempotent`, o con `Script-Migration -Idempotent` en la Consola del Administrador de paquetes de Visual Studio. Ni crear migraciones ni generar scripts requiere conexión a la base de datos.
- Guarda los scripts en `database/scripts/` con nombres numerados, y agrega un `database/README.md` que explique cómo ejecutarlos (por ejemplo, desde SQL Server Management Studio) y en qué orden.
- La cadena de conexión va en la configuración, con un valor de ejemplo en el repositorio. Las credenciales reales van en *user secrets* o en un archivo local excluido. **Nunca contraseñas en el repositorio.**

### 9.2 Información que se guarda

| Registro | Contenido mínimo |
|---|---|
| Usuarios | Identificador, nombre de usuario, hash de contraseña, perfil, estado de la cuenta |
| Intersecciones | Identificador, nombre, tipo (física o virtual), accesos |
| Accesos y sensores | Acceso por intersección (N, S, E, O); sensores S1 a S3 con su ubicación y acceso |
| Estados semafóricos (cambios de señal) | Intersección, acceso, color anterior y nuevo, fecha y hora, origen (real, emulado o simulado) |
| Eventos de sensores y fases | Cambios de sensor y de fase (no cada lectura por segundo) |
| Acciones manuales | Usuario, intersección, acceso, motivo, estado previo, resultado, fecha y hora |
| Solicitudes de emergencia | Solicitante, tipo de vehículo, descripción, intersección, acceso, estado y tiempos (recepción, verde y cierre) |
| Coordinación | Activación o desactivación del corredor y retenciones, con su motivo |
| Configuración | Parámetros vigentes e historial de cambios con el usuario responsable |
| Sesiones | Inicios y cierres de sesión, para el historial |

- El estado en vivo de los sensores vive en memoria. En la base de datos se guardan los **cambios** y las **acciones**.
- Guardar cada lectura por segundo es opcional y solo se hará si la asignatura lo exige **[POR CONFIRMAR: PC-17]**.
- Los datos de referencia (intersecciones A y B, accesos, sensores y parámetros por defecto) van en las migraciones (`HasData`), para que queden en los scripts.

---

## 10. Estructura de carpetas

Todo vive dentro de una **única carpeta raíz**, la carpeta donde te ejecutan. Los nombres de la solución y de los proyectos son una propuesta **[POR CONFIRMAR: PC-20]**. Lo que sí está confirmado es la carpeta `Semaforos_Inteligentes` con su archivo `.ino`.

```
<carpeta raíz>/
├── SemaforosInteligentes.sln
├── Semaforos_Inteligentes/
│   └── Semaforos_Inteligentes.ino          ← firmware (solo archivos del sketch aquí)
├── src/
│   └── SemaforosInteligentes.Web/          ← ASP.NET Core MVC
│       ├── Controllers/
│       ├── Models/                          ← ViewModels y DTO
│       ├── Entities/                        ← entidades de EF Core
│       ├── Data/                            ← DbContext, configuraciones, Migrations/
│       ├── Services/
│       │   ├── Arduino/                     ← servicio serial, protocolo, emulador
│       │   ├── Motor/                       ← motor de intersección (reglas de control)
│       │   ├── Simulacion/                  ← intersección B y tráfico simulado
│       │   ├── Coordinacion/
│       │   └── Registro/                    ← cola de eventos → base de datos
│       ├── Views/
│       └── wwwroot/
├── tests/
│   └── SemaforosInteligentes.Tests/        ← pruebas del motor, protocolo y permisos
├── database/
│   ├── scripts/
│   └── README.md
├── docs/
│   ├── ESPECIFICACION.md                    ← este documento
│   ├── PROGRESO.md
│   ├── guia-pines-y-cableado.md
│   └── referencias/                         ← prototipo HTML u otros materiales, si los agregan
└── .gitignore                               ← bin/, obj/, .vs/ y secretos
```

Antes de crear esta estructura, revisa lo que ya existe y adapta el plan sin perder trabajo.

> **Nombres confirmados (2026-11-28, F0-5 y PC-20).** El equipo ya había creado la solución con Visual Studio 2026, así que se conservaron sus nombres y su formato: la única solución es `Semaforos_Inteligentes.slnx` (el formato nuevo que reemplaza al `.sln`), el proyecto web está en `src/Semaforos_Inteligentes.Web/` y las pruebas en `tests/Semaforos_Inteligentes.Tests/`. En `docs/referencias/simulador-firmware/` está el simulador de la lógica del firmware, que no forma parte de la solución.

---

## 11. Fases de implementación

Cada fase termina con compilación, pruebas, actualización de `docs/PROGRESO.md`, un resumen para el equipo y una **pausa para confirmar** (sección 1).

| Fase | Objetivo | Entregables | Se cierra cuando… |
|---|---|---|---|
| **0. Reconocimiento** | Entender qué existe | Inventario de la carpeta raíz (firmware, archivos Python antiguos, soluciones previas), `docs/ESPECIFICACION.md`, `docs/PROGRESO.md` y la lista de preguntas de la sección 13 que bloquean las primeras fases | El equipo confirma el plan y responde las preguntas urgentes |
| **1. Firmware** | Adaptar los pines y la carpeta | `.ino` migrado o creado con los pines nuevos, lógica conservada, revisión de pin 13, `Serial3` y pines 0 y 1, y `docs/guia-pines-y-cableado.md` | El firmware compila, y el equipo lo sube y supera la prueba de luces y la detección de sensores |
| **2. Solución y esqueleto** | Crear la base de la aplicación | `.sln`, proyecto MVC, proyecto de pruebas, configuración (`appsettings`: puerto, baudios, emulador) y una página inicial | Abre y corre con F5 en Visual Studio Community |
| **3. Base de datos** | Modelo de datos | Entidades, `DbContext`, configuraciones, migración inicial, datos de referencia, scripts idempotentes y `database/README.md` | El equipo ejecuta los scripts en su SQL Server sin errores y la aplicación se conecta |
| **4. Comunicación serial** | Conectar con el Arduino | Servicio serial (lectura, interpretación, envío, espera de `resp`, reconexión), estado en memoria de A, motor de intersección en C#, emulador de A, registro de eventos y pruebas | Con el emulador, y luego con el Arduino real, el estado se ve en un endpoint JSON y los eventos llegan a la base de datos |
| **5. Usuarios y permisos** | Seguridad de acceso | Inicio de sesión, perfiles, autorización en el servidor, primer administrador y administración de usuarios | Se cumplen las pruebas P-07 y P-08 |
| **6. Intersección B y coordinación** | Segunda intersección | Simulador de B con el mismo motor, tráfico simulado y lógica de coordinación, más los cambios de firmware si se confirman PC-01 y PC-05 | Las pruebas del motor pasan y la coordinación se comporta como se confirmó |
| **7. Interfaz** | Pantallas completas | Mapa en vivo, turno manual, emergencias, historial, rendimiento y parámetros | Cada perfil ve y puede hacer solo lo que le corresponde, en computadora y celular |
| **8. Integración y pruebas** | Validación final | Pruebas P-01 a P-10 documentadas (escenario, pasos, resultado esperado, resultado obtenido, estado), README general y limitaciones conocidas | El equipo valida las pruebas con la maqueta |

Puedes ajustar este orden si lo justificas. Por ejemplo, las fases 5 a 7 pueden avanzar con el emulador mientras la maqueta no esté lista.

---

## 12. Pruebas de aceptación

| Prueba | Procedimiento | Resultado esperado |
|---|---|---|
| P-01 Sin vehículos | Todos los accesos libres | Todo en rojo |
| P-02 Demanda individual | Activar un sensor de un acceso | Ese acceso recibe verde según la lógica |
| P-03 Solicitudes simultáneas | Activar varios accesos a la vez | Se aplican la fila y el desempate N → S → E → O |
| P-04 Transición segura | Terminar un verde | Verde → amarillo → despeje → siguiente acceso |
| P-05 Extensión del verde | Mantener detección en el acceso activo | El verde se extiende hasta el máximo |
| P-06 Vía receptora saturada | Alta ocupación en el acceso receptor (en B) | Se aplica la retención configurada |
| P-07 Permisos | Intentar operar como visualizador, también con una petición directa | La acción se rechaza en el servidor |
| P-08 Administración | Crear, modificar y deshabilitar una cuenta | Los cambios se guardan y los permisos se aplican |
| P-09 Emergencia | Solicitud desde una cuenta autorizada | Se registra y se atiende con una transición segura |
| P-10 Historial | Hacer cambios y solicitudes | Los eventos quedan guardados y se pueden consultar |
| P-11 Corredor Este–Oeste | Llenar los 6 sensores de un sentido (Oeste de A y de B, o Este de B y de A) durante 4 s | A y B dan verde a Este y Oeste a la vez, con Norte y Sur en rojo; termina sin vehículos en Este y Oeste, o a los 35 s si esperan Norte o Sur |

Agrega pruebas de corredor Este–Oeste una vez confirmadas sus reglas. **Agregada P-11 el 2026-12-06.**

---

## 13. Confirmado y por confirmar

### Confirmado

- Alcance: **1 intersección física (A) y 2 digitales** (el gemelo de A y B virtual adyacente, que se coordina con A).
- Always-Red, fila de espera, desempate N → S → E → O, extensión del verde, transiciones seguras y tiempos de la sección 5.4.
- Arduino Mega 2560, 3 LED y 3 sensores por acceso, y la **nueva tabla de pines** (sección 4.3).
- Firmware en `Semaforos_Inteligentes/Semaforos_Inteligentes.ino`.
- Protocolo serial actual (sección 5.5).
- Visual Studio Community, C#, ASP.NET Core MVC, EF Core y SQL Server. Sin Python y sin VS Code.
- Comunicación directa por USB con `System.IO.Ports` desde un servicio en segundo plano de ASP.NET Core.
- SQL Server externo. Claude Code genera las entidades, el contexto, las migraciones y los scripts, pero no administra la instancia.
- Los cuatro perfiles, la validación de permisos en el servidor y las contraseñas con hash.
- Reglas del control manual y del módulo de emergencias (secciones 8.4 y 8.5), información que se guarda (9.2), exclusiones (2.3) y actualización de la interfaz aproximadamente cada segundo.

### Por confirmar (pregunta antes de implementar)

| ID | Tema |
|---|---|
| PC-01 | Corredor: ¿verde a Este y Oeste **a la vez** (solo recto)? Requiere cambiar el firmware. **Resuelto el 2026-12-05: sí, solo para los accesos con vehículos (Always-Red). Motor en C# en la Fase 6A; firmware en la Fase 6B.** |
| PC-02 | Corredor: máximo de 30 s si Norte o Sur esperan. **Resuelto el 2026-12-05: 35 s.** |
| PC-03 | ¿Se rechaza el turno manual si el acceso no tiene vehículos? **Resuelto el 2026-11-28 (F0-4): sí se rechaza; la emergencia se atiende aunque no haya vehículos.** |
| PC-04 | ¿El operador puede rechazar emergencias pero no crearlas? **Resuelto el 2026-12-05: sí; crean emergencias el administrador y el solicitante, y las rechazan el administrador y el operador.** |
| PC-05 | Retención hacia la vía receptora: criterio de saturación, tiempo máximo y comandos nuevos en el firmware. **Resuelto el 2026-12-05 y el 2026-12-06: llena = 3 sensores durante 3 s; retención de 20 s como máximo; sin retención con el corredor ni con el acceso que alimenta también lleno. Comando `X` en la sección 5.6 (firmware en la Fase 6B).** |
| PC-06 | B ubicada al este de A sobre el eje Este–Oeste. **Resuelto el 2026-12-05: sí.** |
| PC-07 | Quién controla los escenarios o la intensidad del tráfico de B. **Resuelto el 2026-12-05: el administrador y el operador.** |
| PC-08 | Modelo real de los sensores y nivel lógico al detectar. |
| PC-09 | Uso del pin 13 (LED integrado) y de los pines 14 y 15 (`Serial3`) en la maqueta. |
| PC-10 | Alimentación por USB o fuente externa de 5 V para los sensores. |
| PC-11 | Autenticación: cookies con tabla propia o ASP.NET Core Identity. **Resuelto el 2026-11-29: cookies con tabla propia `Usuarios` y `PasswordHasher<T>`.** |
| PC-12 | Cómo se crea el primer administrador. **Resuelto el 2026-12-05: al arrancar, si no existe ningún administrador, la aplicación lo crea con `AdminInicial` de los user secrets (ver `docs/usuarios-y-permisos.md`).** |
| PC-13 | Consulta periódica o SignalR. **Resuelto el 2026-11-29: consulta periódica del endpoint `/api/estado/a`.** |
| PC-14 | Cambiar el orden de desempate en A (no existe el comando en el firmware). **En parte desde el 2026-12-06 (Fase 7C): se cambia solo en B; para A haría falta un comando nuevo en el firmware.** |
| PC-15 | Reenviar al Arduino los parámetros guardados tras cada reinicio. **Resuelto el 2026-11-29: sí, con `T` al recibir `inicio` y comprobación con `K`.** |
| PC-16 | Emulador de A para desarrollo y demostraciones, con aviso visible. **Resuelto el 2026-11-29: sí, activado solo con `Arduino:UsarEmulador`.** |
| PC-17 | Guardar o no cada lectura por segundo. **Resuelto el 2026-12-05: solo los cambios, por ahora.** |
| PC-18 | Versión de .NET instalada en Visual Studio Community. **Resuelto el 2026-11-28: .NET 10 (LTS), con Visual Studio Community 2026. El 2026-12-05 el equipo confirmó que todos usan Visual Studio Community 2026 y que, por ahora, se ejecuta solo en local.** |
| PC-19 | Número del puerto COM del Arduino. **Resuelto el 2026-11-29: cada computadora lo pone en sus user secrets (`Arduino:Puerto`).** |
| PC-20 | Nombres de la solución y de los proyectos. **Resuelto el 2026-11-28 (F0-5): `Semaforos_Inteligentes.slnx`, `src/Semaforos_Inteligentes.Web/` y `tests/Semaforos_Inteligentes.Tests/` (ver la nota de la sección 10).** |
| F0-11 | Eliminar cuentas de usuario. **Resuelto el 2026-12-05: solo se eliminan las cuentas sin historial; las demás se deshabilitan.** |
| — | Umbral de "tránsito denso" para activar el corredor (sin definir). **Resuelto el 2026-12-05: los 6 sensores de un sentido llenos durante 4 s.** |
| F0-10 | «Cómo terminó cada verde» necesita que el controlador informe el motivo. **Resuelto el 2026-12-06 (propuesta 7C-1): campo `fin` en cada `AMARILLO` (sección 5.6), en el motor en C# y en el firmware 6B.** |
| 7B-1 a 7B-4 | Avance, rechazo, cancelación y escenario «Ambulancia» de las emergencias. **Propuestas aceptadas el 2026-12-06 (sección 8.5).** |
| 7C-2 y 7C-3 | Parámetros editables y periodo de Rendimiento. **Propuestas aceptadas el 2026-12-06 (sección 8.3).** |

---

## 14. Lo que no debes hacer

- Crear un backend en Python o cualquier intermediario entre el Arduino y ASP.NET Core.
- Configurar el proyecto para VS Code.
- Conectarte a la instancia de SQL Server o ejecutar migraciones contra ella.
- Guardar contraseñas, cadenas de conexión reales o secretos en el repositorio.
- Mostrar datos inventados como si fueran de la intersección física.
- Reenviar texto escrito por el usuario directamente al puerto serial.
- Borrar o sobrescribir trabajo existente sin preguntar.
- Implementar funcionalidades fuera de esta especificación o recuperar diseños descartados.
- Avanzar a la siguiente fase sin la confirmación del equipo.
