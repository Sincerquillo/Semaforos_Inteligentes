# Guía de pines, cableado y pruebas — Intersección A

Firmware: `Semaforos_Inteligentes/Semaforos_Inteligentes.ino`
Versión de esta guía: **Fase 1, paso 1B** (2026-11-28), con lo agregado en la **Fase 6B** (2026-12-06): comando `X`, turno `CORREDOR`, campos `corr`, `ret` y `fin`, y la prueba 7.10.

Esta guía explica cómo conectar los semáforos y los sensores al Arduino Mega 2560 y cómo comprobar, paso a paso, que todo funciona.

- Las secciones 1 a 6 sirven para **armar y revisar el cableado**.
- La sección 7 sirve para **probar la lógica del semáforo**: fila de espera, extensión del verde, turno manual, emergencia, cambio de tiempos y, desde la Fase 6B, la coordinación A–B.
- Los pines y el cableado no cambiaron en la Fase 6B: para cargar el firmware nuevo basta con subirlo desde el Arduino IDE (sección 4).

---

## 1. Tabla de pines

Cada vía tiene sus 3 luces y, justo después, sus 3 sensores.

| Vía | LED rojo | LED amarillo | LED verde | Sensor S1 | Sensor S2 | Sensor S3 |
|---|---:|---:|---:|---:|---:|---:|
| Norte | 4 | 5 | 6 | 7 | 8 | 9 |
| Sur | 10 | 11 | 12 | 13 | 14 | 15 |
| Este | 22 | 23 | 24 | 25 | 26 | 27 |
| Oeste | 28 | 29 | 30 | 31 | 32 | 33 |

- **S1** es el sensor más cercano a la intersección (a 3 cm de la línea de pare), **S2** el intermedio (9 cm) y **S3** el más lejano (15 cm).
- Dónde están en la placa: los pines 4 a 13 están en la fila de arriba, en la zona rotulada «PWM». Los pines 14 y 15 están en esa misma fila, en la zona «COMMUNICATION», rotulados «TX3 14» y «RX3 15». Los pines 22 a 33 están en el conector doble del extremo opuesto al USB, donde cada pin tiene su número impreso al lado.

### Pines con algo especial

| Pin | Qué pasa | Qué hacer |
|---|---|---|
| 0 y 1 | Son la comunicación USB con la computadora | No conectar nada |
| 13 (S1 Sur) | La placa tiene ahí su LED integrado «L» | Nada. El LED «L» se encenderá y apagará al ritmo de ese sensor, y parpadea cuando la placa se reinicia. Es normal (ver la sección 6, paso 5) |
| 14 y 15 (S2 y S3 Sur) | Son el puerto `Serial3` del Mega | Nada. El firmware no usa `Serial3`, así que funcionan como entradas normales |

Pines libres: 2, 3, 16 a 21, 34 a 53 y A0 a A15.

---

## 2. Cómo conectar cada cosa

> **Regla de oro:** conecten y desconecten cables siempre **con el USB desconectado**.

### Semáforos con LED sueltos

Cada LED lleva su propia resistencia de 220 a 330 Ω:

```
Pin del Arduino ──[ resistencia 220–330 Ω ]──► pata LARGA del LED (+)
                                               pata CORTA del LED (−) ──► GND
```

La pata corta es la del lado plano del LED. Si un LED queda al revés no se daña, pero no enciende.

### Módulos de semáforo

Ya traen las resistencias. Normalmente tienen 4 pines:

| Pin del módulo | Se conecta a |
|---|---|
| R (rojo) | Pin del LED rojo de esa vía |
| Y (amarillo) | Pin del LED amarillo |
| G (verde) | Pin del LED verde |
| GND (o «−») | GND |

### Sensores infrarrojos (FC-51 o TCRT5000)

| Pin del sensor | Se conecta a |
|---|---|
| VCC | 5V |
| GND | GND |
| OUT (a veces D0 o DO) | Pin del sensor (tabla de la sección 1) |

Si el módulo también tiene un pin **A0**, no se usa.

Casi todos estos módulos tienen un **tornillo** (potenciómetro) para ajustar la distancia de detección y un **LED propio** que se enciende cuando detecta algo. Ese LED es muy útil para ajustar cada sensor.

### GND común

Todos los GND (el del Arduino, los de los semáforos y los de los sensores) deben estar unidos. Lo más cómodo es usar una línea de la protoboard como «línea de GND» y conectarla a un pin GND del Arduino.

---

## 3. Alimentación

- **Empiecen solo con el USB.** El USB lleva los datos y la energía.
- Con los 12 sensores conectados, el USB puede quedar cerca de su límite (500 mA). Si la placa **se reinicia sola** o los sensores **fallan cuando está todo conectado**, se usará una fuente externa de 5 V y 2 A **solo para los sensores**:
  - el VCC de los sensores va al + de la fuente;
  - el GND de la fuente se une al GND del Arduino;
  - **nunca** conecten la fuente al pin 5V del Arduino mientras el USB esté conectado.
- Esta parte está pendiente de confirmar por el equipo (PC-10).

---

## 4. Preparar el Arduino IDE

1. Conecten el Mega por USB.
2. Abran `Semaforos_Inteligentes/Semaforos_Inteligentes.ino` con el Arduino IDE (menú **Archivo → Abrir**).
3. En **Herramientas → Placa**, elijan **Arduino Mega or Mega 2560**. En **Herramientas → Procesador**, elijan **ATmega2560 (Mega 2560)**.
4. En **Herramientas → Puerto**, elijan el puerto del Mega.
   - En la computadora donde se revisó el proyecto, **`COM3` no es el Arduino** (es un puerto interno de Intel). Si no saben cuál es, desconecten el Mega, miren la lista, vuelvan a conectarlo y elijan el puerto que aparece nuevo.
5. Pulsen **Verificar** (el botón ✓). Debe terminar sin errores.
6. Pulsen **Subir** (el botón →).

> **Un programa a la vez:** el puerto USB solo lo puede usar un programa. Si la subida falla con un error de puerto ocupado o «acceso denegado», cierren el Monitor Serie de otras ventanas y **detengan la aplicación web** si está encendida (Shift+F5 en Visual Studio). Y antes de ejecutar la aplicación, cierren el Monitor Serie. Cómo conectar la aplicación con el Arduino: [conexion-arduino.md](conexion-arduino.md).

### Cómo usar el Monitor Serie

1. Ábranlo desde **Herramientas → Monitor Serie**.
2. Elijan **115200 baudios**. Con otra velocidad se ven símbolos raros.
3. En la lista de fin de línea, elijan **Nueva línea** (o «Ambos NL & CR»). Si eligen la opción sin fin de línea, el Arduino nunca recibe el comando completo.
4. Para enviar un comando, escríbanlo en el cuadro de mensaje y pulsen Enter. Da igual si usan mayúsculas o minúsculas, y los espacios se ignoran.

Al abrir el Monitor Serie la placa suele reiniciarse sola: es normal, y por eso verán otra vez la prueba de luces.

---

## 5. Comandos y mensajes

### Comandos

| Comando | Qué hace |
|---|---|
| `?` | Responde con el estado completo en ese momento |
| `K` | Responde con los tiempos configurados (mensaje `config`) |
| `M,N` (o `S`, `E`, `O`) | Pide un **turno manual** de 8 s para ese acceso |
| `E,N` (o `S`, `E`, `O`) | Pide una **emergencia**: verde de 10 s para ese acceso |
| `C` | Cancela la emergencia |
| `T,VMAX,15000` | Cambia un tiempo, en milisegundos (sección 7.8) |
| `X,1,-` o `X,0,O` | **Coordinación A–B (firmware de la Fase 6B):** pide el corredor Este–Oeste (`X,1,-`) o retiene accesos (`X,0,O` retiene el Oeste). Cada `X` vale 3 s; la aplicación lo repite cada segundo (sección 7.10) |

`M`, `E`, `C`, `T` y `X` siempre responden con un mensaje `resp`, que dice si la orden se aceptó (`"ok":true`) o por qué no (`"ok":false` y el motivo en `msg`).

### Mensajes que envía el Arduino

| Mensaje | Cuándo | Ejemplo |
|---|---|---|
| `inicio` | Al terminar la prueba de luces | `{"tipo":"inicio","msg":"Semaforo listo"}` |
| `estado` | Cada segundo y al recibir `?` | ver abajo |
| `fase` | Cada vez que cambia la fase, el acceso activo o el turno. En cada amarillo agrega `fin`: por qué terminó el verde (Fase 6B) | `{"tipo":"fase","ms":20150,"fase":"VERDE","activo":"N","turno":"NORMAL"}` y `{"tipo":"fase","ms":26150,"fase":"AMARILLO","activo":"N","turno":"NORMAL","fin":"SIN_DEMANDA"}` |
| `luz` | Cada vez que un semáforo cambia de color | `{"tipo":"luz","ms":26150,"acceso":"N","de":"V","a":"A"}` |
| `sensor` | Cada vez que un sensor cambia | `{"tipo":"sensor","ms":15230,"acceso":"N","sensor":1,"valor":1}` |
| `config` | Al recibir `K` | `{"tipo":"config","VMIN":6000,"VMAX":20000,"EXT":2000,"AMA":3000,"DES":1000,"MAN":8000,"EMG":10000}` |
| `resp` | Al recibir `M`, `E`, `C`, `T` o un comando desconocido | `{"tipo":"resp","cmd":"M,E","ok":true,"msg":"Turno manual aceptado"}` |

### Cómo leer el mensaje `estado`

```json
{"tipo":"estado","ms":21000,"fase":"VERDE","activo":"N","turno":"NORMAL","t":850,"luces":"VRRR","sensores":["100","000","010","000"],"ocup":[1,0,1,0],"fila":"E","emerg":"-","manual":"-","corr":0,"ret":""}
```

| Campo | Significado |
|---|---|
| `ms` | Milisegundos desde que arrancó la placa |
| `fase` | `REPOSO` (todo en rojo, nadie espera), `VERDE`, `AMARILLO` o `DESPEJE` (todo en rojo un momento, entre un verde y el siguiente) |
| `activo` | Acceso en verde o en amarillo (`-` = ninguno, y también en el corredor, porque son Este y Oeste a la vez) |
| `turno` | `NORMAL`, `MANUAL`, `EMERGENCIA` o `CORREDOR` (Este y Oeste en verde a la vez, Fase 6B) |
| `t` | Milisegundos que lleva la fase actual |
| `luces` | Color de cada semáforo en el orden **N, S, E, O** (`R` rojo, `A` amarillo, `V` verde) |
| `sensores` | Un texto por acceso (N, S, E, O) con S1, S2 y S3 (`1` = detecta). `"100"` = solo S1 detecta |
| `ocup` | Ocupación aproximada de cada acceso: cuántos de sus sensores detectan (0 a 3). **No es una cuenta de vehículos** |
| `fila` | Accesos que esperan turno, en orden (vacío si nadie espera) |
| `emerg` | Acceso con una emergencia pendiente o en verde (`-` = ninguno) |
| `manual` | Acceso con un turno manual pendiente o en verde (`-` = ninguno) |
| `corr` | `1` si la aplicación pide el corredor Este–Oeste (comando `X`, Fase 6B); si no, `0` |
| `ret` | Accesos retenidos por la coordinación (vacío si no hay ninguno) |

En el ejemplo: el Norte está en verde desde hace 0,85 s y el Este espera su turno. Si el `estado` no trae `corr` ni `ret`, la placa tiene un firmware anterior a la Fase 6B.

---

## 6. Orden de armado (revisión del cableado)

Avancen un paso a la vez. Si algo falla, no sigan: revisen la sección 8.

### Paso 1 — Subir el código sin nada conectado

1. Con **nada** conectado a la placa (solo el USB), suban el firmware (sección 4).
2. Abran el Monitor Serie. Deben ver `{"tipo":"inicio","msg":"Semaforo listo"}`, un primer `estado`, un mensaje `fase` con `"REPOSO"` (después de 1 s de despeje) y luego un `estado` cada segundo.
3. Escriban `?` y pulsen Enter. Debe llegar un `estado` al instante. Comprueben:
   - `"luces":"RRRR"` y `"fase":"REPOSO"`;
   - `"sensores":["000","000","000","000"]`: sin sensores conectados, todo debe leerse como «sin vehículo»;
   - `"ocup":[0,0,0,0]` y `"fila":""`.
4. Escriban `K`. Debe llegar el mensaje `config` con los tiempos de la sección 5.
5. Escriban `M,N`. Debe llegar una `resp` con `"ok":false` y «Sin vehiculos detectados en N».

> Si en el punto 3 el S1 Sur aparece como `1` (`"sensores":["000","100",…]`) sin nada conectado, anótenlo y avísenme: es un problema conocido del LED «L» en algunas placas compatibles (sección 8).

### Paso 2 — Un semáforo y la prueba de luces

1. Desconecten el USB.
2. Conecten **solo el semáforo Norte** (pines 4, 5 y 6, más GND).
3. Conecten el USB, o pulsen el botón **RESET** de la placa.
4. Miren la **prueba de luces**: se enciende el rojo, luego el amarillo y luego el verde del Norte, cada uno solo y durante 0,4 s. Después la placa sigue probando los pines de los otros semáforos (unos 3,6 s en los que no se ve nada, porque todavía no están conectados).
5. Al final, el Norte debe quedar en **rojo**.

Si los colores salen en otro orden, hay cables cruzados: comparen con la tabla de la sección 1.

### Paso 3 — Los otros semáforos

Conecten **un semáforo a la vez** (Sur, Este y Oeste), siempre con el USB desconectado, y repitan la prueba con RESET. Al final, la prueba debe recorrer los 12 colores en este orden: Norte (rojo, amarillo, verde), Sur, Este y Oeste. Después, los 4 semáforos deben quedar en rojo.

### Paso 4 — Sensores del Norte

1. Desconecten el USB y conecten los 3 sensores del Norte (pines 7, 8 y 9, más 5V y GND).
2. Conecten el USB y abran el Monitor Serie.
3. Pongan un carrito (o la mano) delante de **S1**. Deben ver:
   - `{"tipo":"sensor",…,"acceso":"N","sensor":1,"valor":1}`;
   - enseguida, el semáforo Norte pasa a **verde** (mensajes `luz` de `R` a `V` y `fase` `VERDE`). Es la lógica funcionando.
4. Quiten el carrito. Deben ver el mensaje `sensor` con `"valor":0`. Unos segundos después, el Norte pasa a amarillo y luego a rojo.
5. Repitan con S2 (`"sensor":2`) y S3 (`"sensor":3`).
6. Con los tres detectando a la vez, escriban `?`: deben ver `"sensores":["111",…]` y `"ocup":[3,…]`.
7. Si un sensor no detecta o detecta siempre, ajusten su tornillo (potenciómetro) mirando el LED del módulo.

### Paso 5 — Sensores del Sur (pines 13, 14 y 15)

Repitan el paso 4 con el Sur. Además:

- **LED «L» de la placa:** con sensores activos en bajo (como los FC-51 y TCRT5000), el LED «L» queda **encendido mientras S1 Sur no detecta** y se **apaga cuando detecta**. Es normal. Anoten si se comporta así.
- S2 y S3 Sur (pines 14 y 15) deben funcionar igual que los demás sensores.

### Paso 6 — Sensores del Este y del Oeste

Repitan el paso 4 con el Este (pines 25, 26 y 27) y el Oeste (pines 31, 32 y 33).

### Paso 7 — Todo conectado

Con los 4 semáforos y los 12 sensores conectados, dejen la placa funcionando unos minutos y muevan carritos por todos los accesos. Si la placa se reinicia sola (vuelve a hacer la prueba de luces sin que nadie pulse RESET) o los sensores empiezan a fallar, revisen la sección 3 (alimentación).

---

## 7. Pruebas de la lógica

Con todo conectado y el Monitor Serie abierto. Tiempos de referencia: verde mínimo 6 s, fin por falta de detección 2 s, verde máximo 20 s, amarillo 3 s, despeje 1 s, turno manual 8 s y emergencia 10 s.

> Un carrito «cuenta» si está delante de **cualquiera** de los 3 sensores de su acceso.

### 7.1 P-01 — Sin vehículos

Sin carritos, después de la prueba de luces: los 4 semáforos en rojo, `"fase":"REPOSO"` y `"fila":""`. Nunca debe aparecer un verde.

### 7.2 P-02 — Un solo acceso

1. Pongan un carrito en el Norte y déjenlo ahí 2 o 3 segundos. El Norte pasa a verde enseguida.
2. Quítenlo. El verde dura **al menos 6 s** desde que empezó. Después pasa a amarillo (3 s), luego a rojo, y tras 1 s de despeje vuelve `"fase":"REPOSO"`.

### 7.3 P-03 — Varios accesos a la vez y desempate

1. Pongan carritos en el **Sur, el Este y el Oeste** (no en el Norte) y pulsen **RESET**.
2. Como al arrancar los tres piden paso a la vez, se atienden en el orden de desempate: **Sur, luego Este, luego Oeste**.
3. Para no esperar 20 s por acceso, quiten cada carrito cuando su semáforo se ponga en verde: ese verde terminará a los 6 s.

Si un acceso llega **después** que otro, se respeta el orden de llegada y no el de desempate.

### 7.4 P-04 — Transición segura

En cualquier cambio, los mensajes `luz` deben seguir siempre este orden para un acceso: `R → V`, luego `V → A`, luego `A → R`. **Nunca** debe aparecer `V → R`, y el campo `luces` **nunca** debe tener dos `V`. Entre el `A → R` de un acceso y el `R → V` del siguiente pasa 1 s (despeje).

### 7.5 P-05 — Extensión del verde

1. Dejen un carrito **quieto** en el Norte, sin carritos en los otros accesos.
2. El verde se extiende hasta el **máximo de 20 s**. Luego pasa a amarillo y a rojo.
3. Como el carrito sigue ahí, el Norte vuelve a pedir paso y, como nadie más espera, recibe verde otra vez después del despeje. Es lo que pide la especificación: al llegar al máximo, el acceso tiene que volver a pedir paso.
4. Si durante el verde del Norte ponen un carrito en otro acceso, ese acceso recibe el verde cuando el Norte llegue a sus 20 s, antes que el Norte vuelva a tenerlo, porque llegó primero a la fila.

### 7.6 Turno manual

1. Pongan carritos en el Norte y en el Este. Esperen a que el Norte esté en verde.
2. Escriban `M,E`. Respuesta: `"ok":true` y «Turno manual aceptado».
3. El verde del Norte termina **cuando cumple sus 6 s mínimos**. Luego vienen el amarillo y el despeje, y el Este recibe verde con `"turno":"MANUAL"` durante **8 s**. Después vuelve el control normal.
4. Mientras dura ese turno manual, escriban `M,N`. Respuesta: `"ok":false` y «Ya hay un turno manual en curso». Se atiende un turno manual a la vez.
5. Escriban `M,S` sin carrito en el Sur. Respuesta: `"ok":false` y «Sin vehiculos detectados en S» (Always-Red).
6. Si piden un turno manual para el acceso que **ya está en verde**, ese verde sigue y pasa a ser un turno manual de 8 s, contados desde la orden.

Entre dos órdenes manuales aceptadas tienen que pasar al menos 5 s. Si no, la respuesta es «Espere 5 s entre ordenes manuales».

### 7.7 Emergencia

1. Pongan un carrito en el Norte. Cuando esté en verde, escriban `E,O` (sin carrito en el Oeste).
2. Respuesta: `"ok":true` y «Emergencia aceptada». El Norte pasa a amarillo **enseguida**, sin esperar sus 6 s. Después del despeje, el Oeste recibe verde con `"turno":"EMERGENCIA"` durante **10 s**, aunque no tenga carritos. Luego vuelve el control normal.
3. Repitan, y durante el verde de emergencia escriban `C`. Respuesta: «Emergencia cancelada», y el Oeste pasa a amarillo enseguida.
4. Escriban `C` sin emergencia. Respuesta: `"ok":false` y «No hay emergencia en curso».
5. Durante una emergencia, escriban `M,N`. Respuesta: `"ok":false` y «Hay una emergencia en curso». Un turno manual que todavía esperaba se descarta cuando llega una emergencia.

### 7.8 Cambio de tiempos

1. Escriban `T,AMA,1000`. Respuesta: `"ok":false` y «Fuera de rango: 2000 a 10000 ms». El amarillo nunca puede durar menos de 2 s.
2. Escriban `T,VMAX,10000`. Respuesta: `"ok":true` y «VMAX = 10000 ms». Con `K` verán el valor nuevo, y en la prueba 7.5 el verde durará 10 s.
3. Pulsen **RESET** y escriban `K`: `VMAX` vuelve a `20000`. Los tiempos se guardan en la memoria RAM y se pierden al reiniciar.

Límites que acepta `T` (en milisegundos). El del amarillo viene de la especificación; los demás son una propuesta (F0-9):

| Parámetro | Qué es | Mínimo | Máximo |
|---|---|---:|---:|
| `VMIN` | Verde mínimo (no puede ser mayor que `VMAX`) | 1000 | 60000 |
| `VMAX` | Verde máximo (no puede ser menor que `VMIN`) | 1000 | 120000 |
| `EXT` | Fin por falta de detección | 500 | 10000 |
| `AMA` | Amarillo | 2000 | 10000 |
| `DES` | Despeje (todo en rojo) | 500 | 10000 |
| `MAN` | Turno manual | 1000 | 60000 |
| `EMG` | Verde de emergencia | 1000 | 60000 |

### 7.9 Autonomía (opcional)

Conecten el Arduino a un cargador USB de celular en lugar de la computadora. La intersección debe funcionar igual con los carritos: el Arduino no necesita la computadora para controlar los semáforos.

### 7.10 Coordinación A–B y motivo del fin del verde (firmware de la Fase 6B)

Solo con el firmware de la Fase 6B (el `estado` trae `corr` y `ret`). En el Monitor Serie, cada `X` vale **3 s**: para mantenerlo, escríbanlo de nuevo cada 2 s más o menos. La aplicación, en cambio, lo repite sola cada segundo.

1. **Corredor:** pongan carritos en el Este y en el Oeste y escriban `X,1,-`. Respuesta: «Coordinacion aplicada». Este y Oeste quedan **en verde a la vez**, con Norte y Sur en rojo, y el `estado` dice `"turno":"CORREDOR"`, `"activo":"-"` y `"corr":1`.
2. **Always-Red en el corredor:** repitan con un carrito solo en el Este. Solo el Este recibe verde; al poner un carrito en el Oeste mientras siguen enviando `X,1,-`, el Oeste se suma al verde.
3. **Sin confirmación:** dejen de escribir `X`. A los 3 s el `estado` dice `"corr":0`; el corredor termina al cumplir su verde mínimo, con amarillo en Este y Oeste juntos y `"fin":"COORDINACION"` en el mensaje `fase`.
4. **Retención:** escriban `X,0,O` (y repítanlo cada 2 s) y después pongan un carrito en el Oeste. El Oeste **no recibe verde** y el `estado` dice `"ret":"O"`. `M,O` responde «Acceso O retenido por coordinacion». Al dejar de escribir `X`, a los 3 s el Oeste recibe su verde. (Un verde que el Oeste ya tenía antes de la retención no se corta.)
5. **Formato:** `X,2,-` responde «Formato: X,<0|1>,<-|accesos>», y `X,1,O`, «El corredor no se combina con retenciones».
6. **Motivo del fin del verde:** en cada `fase` con `"fase":"AMARILLO"` debe aparecer `"fin"`. Por ejemplo, `SIN_DEMANDA` al quitar el carrito (prueba 7.2), `MAXIMO` con el carrito quieto (7.5), `MANUAL` (7.6) y `EMERGENCIA` (7.7).

Con la aplicación conectada (y el Monitor Serie cerrado), el mapa en vivo muestra «Coordinación» en A, y la aplicación envía `X` cuando sus reglas lo deciden (guía [interseccion-b-y-coordinacion.md](interseccion-b-y-coordinacion.md)).

### Qué informar al terminar

Copien esta lista en su respuesta y complétenla:

- Cableado (sección 6):
  - Paso 1 (sin nada conectado): ¿todo `000` y `RRRR`? ¿S1 Sur en `0`?
  - Prueba de luces: ¿los 12 colores encienden en orden? ¿Alguno falla?
  - Sensores: ¿los 12 envían `valor 1` y `valor 0`? ¿Alguno falla?
  - LED «L»: ¿se apaga cuando S1 Sur detecta?
  - Con todo conectado: ¿la placa se reinicia sola?
- Lógica (sección 7): resultado de 7.1 a 7.8 y, con el firmware de la Fase 6B, de 7.10 (bien, o qué pasó distinto).
- Modelo de los sensores (PC-08) y si son LED sueltos o módulos de semáforo.

---

## 8. Problemas comunes

| Problema | Causa probable | Qué hacer |
|---|---|---|
| No aparece nada en el Monitor Serie | Velocidad o puerto incorrectos | Elijan 115200 baudios y el puerto del Mega. Prueben otro cable USB: algunos solo cargan, no pasan datos |
| Aparecen símbolos raros | Velocidad incorrecta | Elijan 115200 baudios |
| El Arduino no responde a `?` | Monitor Serie sin fin de línea | Elijan «Nueva línea» en la lista de fin de línea |
| Una luz no enciende en la prueba | LED al revés, falta la resistencia o el GND, o cable en otro pin | Revisen la polaridad (pata larga hacia el pin) y la tabla de pines |
| Enciende una luz distinta a la esperada | Cables cruzados | Comparen con la tabla de la sección 1 |
| En la prueba se encienden todas las luces de un módulo menos una | El módulo puede ser de «ánodo común» | Avísenme: hay que cambiar el firmware |
| Un sensor marca siempre `1` o siempre `0` | Sensibilidad mal ajustada o cable OUT suelto | Ajusten el tornillo del módulo mirando su LED y revisen el cable OUT |
| Todos los sensores marcan `1` sin nada delante y `0` con un carrito | Los sensores son «activos en alto» | Avísenme: se cambia `SENSOR_ACTIVO_EN_BAJO` a `false` |
| Un sensor detecta solo, sin carritos | Luz del sol o lámparas fuertes, que confunden a los sensores infrarrojos | Prueben con menos luz o tapen el sensor por los costados |
| S1 Sur marca `1` aunque no haya nada conectado | Algunas placas compatibles conectan el LED «L» directo al pin 13 y eso impide leer bien ese pin | Avísenme. La solución sería mover S1 Sur a un pin libre, lo que cambia la tabla confirmada |
| Un acceso con carrito no recibe verde | El sensor no lo detecta, o hay otros accesos antes en la fila | Escriban `?` y miren `sensores` y `fila`. Cada acceso de la fila puede tardar hasta 24 s (20 de verde, 3 de amarillo y 1 de despeje) |
| Con un carrito quieto, el verde dura 20 s, pasa a rojo y vuelve a verde | Es lo esperado (prueba 7.5) | Nada |
| Una orden `M` aceptada no cambia nada enseguida | El verde actual tiene que cumplir sus 6 s mínimos, y luego vienen el amarillo y el despeje | Esperen hasta 10 s |
| La placa se reinicia sola con todo conectado | El USB no da suficiente corriente | Sección 3 (fuente externa para los sensores) |
| Error de puerto ocupado al subir | Otro programa usa el puerto | Cierren el Monitor Serie de otras ventanas (y más adelante, la aplicación web) |
| En la lista de puertos solo está `COM3` | El Mega no está conectado o no fue reconocido (en esa computadora, `COM3` no es el Arduino) | Revisen el cable y vuelvan a conectar el Mega |

---

## 9. Qué viene después

Cuando el equipo confirme que el cableado y la lógica funcionan en la maqueta, la Fase 1 queda cerrada. La Fase 2 crea la solución de Visual Studio con el proyecto web y el proyecto de pruebas.
