# Intersección B y coordinación A–B (Fase 6A)

En la Fase 6A se agregaron:
- la **intersección B virtual**;
- el **tráfico simulado** con escenarios;
- la **coordinación A–B**, decidida en el servidor: el corredor Este–Oeste y la retención hacia la vía receptora.

Todo se prueba con el **emulador de A**. En la **Fase 6B** (2026-12-06) el firmware recibió los mismos comandos: ver «La intersección A con el Arduino» más abajo.

## Ubicación (PC-06)

B está al este de A. Las dos intersecciones están unidas por la vía compartida:

```
              Norte                                Norte
                │                                    │
 Oeste ─── [ A: maqueta ] ═══ vía compartida ═══ [ B: virtual ] ─── Este
                │                                    │
               Sur                                  Sur
```

- **Hacia el este:** lo que entra por el Oeste de A cruza A y llega al **Oeste de B**.
- **Hacia el oeste:** lo que entra por el Este de B cruza B y llega al **Este de A**.

## La intersección B

- Usa el **mismo motor de reglas** que el emulador de A, que es una copia en C# de las reglas del firmware: Always-Red, fila, desempate, verde mínimo, extensión, amarillo, despeje, turno manual y emergencia.
- Usa los **mismos tiempos guardados** que A (tabla `Parametros`) y el orden de desempate `DESEMPATE`.
- Su tráfico lo genera el servidor: los vehículos llegan al azar, ocupan los sensores S1 a S3, esperan en rojo y cruzan en verde.
- Sus datos se rotulan siempre como **simulados**: «Simulación» en la página y `Origen = 'Simulado'` en la base.
- Acepta **turnos manuales** igual que A. Desde la Fase 7B también atiende **emergencias** ([emergencias.md](emergencias.md)).
- Mientras la aplicación está encendida, B guarda sus cambios en la base, del orden de 100 eventos por minuto con tráfico normal. Para pausarlo, elijan el escenario «Sin vehículos».

## Reglas de la coordinación (confirmadas el 2026-12-05 y el 2026-12-06)

El servidor decide y le **pide** a cada intersección lo que corresponde. Los controladores siguen cuidando la seguridad (verde mínimo, amarillo y despeje), como siempre.

### Regla 1 — Corredor Este–Oeste

| | Regla |
|---|---|
| **Cuándo se activa** | Cuando los **6 sensores de un sentido** están llenos **4 s seguidos**: hacia el este, Oeste de A y Oeste de B; hacia el oeste, Este de B y Este de A. Tiene prioridad sobre los demás cambios |
| **Qué hace** | A y B dan verde a **Este y Oeste a la vez**, solo para seguir recto (PC-01). Norte y Sur quedan en rojo |
| **Always-Red** | Un acceso Este u Oeste **sin vehículos espera en rojo** y recibe verde apenas llega uno |
| **Cómo empieza** | Un verde de Norte o Sur termina al cumplir el verde mínimo, con amarillo y despeje. Un verde normal de Este u Oeste se convierte en corredor sin cortarse |
| **Cuándo termina** | Cuando Este y Oeste quedan **sin vehículos en A y en B** (después del verde mínimo), o a los **35 s si esperan vehículos en Norte o Sur** (PC-02). Si Norte y Sur están vacíos, sigue |
| **Después de cortarlo a los 35 s** | No vuelve hasta que **reciban verde** los accesos de Norte y Sur que esperaban |
| **Emergencias** | Una emergencia en A o en B **corta el corredor enseguida** (amarillo y despeje) y recibe su verde |
| **Turnos manuales** | Se **rechazan** mientras el corredor está pedido o activo: «Corredor Este-Oeste activo». Uno que ya estaba en verde termina normalmente |

### Regla 2 — Retención hacia la vía receptora (PC-05)

| | Regla |
|---|---|
| **Vía llena** | Sus **3 sensores activos 3 s seguidos** |
| **Qué se retiene** | Si el **Oeste de B** está lleno, se retiene el **Oeste de A**. Si el **Este de A** está lleno, se retiene el **Este de B** |
| **Qué hace** | El acceso retenido **no recibe verde** y **conserva su lugar en la fila**. Las emergencias sí se atienden. Un turno manual para él se rechaza: «Acceso O retenido por coordinacion» |
| **Máximo** | **20 s de espera** con vehículos en rojo. Después se libera aunque la vía siga llena; si nadie esperaba antes, es el siguiente en recibir verde. Contando amarillo y despeje, son unos 25 s en rojo. No se vuelve a retener hasta que reciba su verde |
| **Cuándo no hay retención** | Con el **corredor activo**. Tampoco si el acceso que alimenta **también está lleno**: entonces ese sentido tiene sus 6 sensores llenos y a los 4 s llega el corredor (decisión del 2026-12-06) |
| **Verde en curso** | Si el acceso ya estaba en verde cuando se llenó la vía, ese verde no se corta: la retención se aplica a su próximo verde |

### Si el servidor deja de confirmar

Mientras hay corredor o retención, el servidor repite el pedido **cada segundo**. Si un controlador pasa **3 s** sin recibirlo, vuelve solo al modo normal; por ejemplo, si se detiene la aplicación. Así ninguna intersección queda bloqueada.

### Parámetros (tabla `Parametros`, script `02`)

| Clave | Valor | Qué es |
|---|---:|---|
| `CORACT` | 4000 | Tiempo con los 6 sensores de un sentido llenos para activar el corredor (ms) |
| `CORMAX` | 35000 | Duración máxima del corredor si esperan vehículos en Norte o Sur (ms, PC-02) |
| `SATUR` | 3000 | Tiempo con los 3 sensores activos para considerar llena una vía (ms) |
| `RETMAX` | 20000 | Espera máxima de un acceso retenido (ms) |

También se usan `VMIN` (duración mínima del corredor) y `EXT` (fin del corredor sin detección). Desde la Fase 7C, el administrador los cambia en **Administración → Parámetros**, sin reiniciar la aplicación ([historial-rendimiento-y-parametros.md](historial-rendimiento-y-parametros.md)).

## La intersección A con el Arduino (Fase 6B)

- **Firmware anterior a la Fase 6B:** no tiene el comando de coordinación. La aplicación lo sabe porque el estado del Arduino no trae los campos `corr` y `ret`, y por eso no le envía nada nuevo. El corredor y la retención del Este de B se aplican **solo en B**, y la retención del Oeste de A no se aplica. El panel «Coordinación A–B» del mapa lo dice.
- **Firmware de la Fase 6B (2026-12-06):** tiene lo mismo que el motor en C#: el comando `X`, el turno `CORREDOR`, los campos `corr` y `ret` y, en cada amarillo, el campo `fin` (por qué terminó el verde). Está en la sección 5.6 de la especificación. En cuanto la aplicación recibe un `estado` con `corr` y `ret`, empieza a enviarle `X` a A también; no hay que configurar nada.
- **Estado del firmware 6B:** compila para el Mega sin advertencias y pasa los 26 escenarios del simulador (`docs/referencias/simulador-firmware`). **No está probado en la maqueta**: los LED y los sensores todavía no están conectados.

### Cargar el firmware 6B en el Mega

1. Cierren la aplicación web (o déjenla detenida en Visual Studio): solo un programa puede usar el puerto.
2. Abran `Semaforos_Inteligentes/Semaforos_Inteligentes.ino` con el Arduino IDE, elijan **Arduino Mega or Mega 2560** y el puerto (COM5), y pulsen **Subir**.
3. Abran el Monitor Serie (115200 baudios, «Nueva línea») y escriban `?`: el `estado` debe terminar con `"corr":0,"ret":""`. Si no los trae, la placa sigue con el firmware anterior.
4. Cierren el Monitor Serie antes de volver a abrir la aplicación.

Las pruebas con los carritos están en la sección 7.10 de la [guía de pines y cableado](guia-pines-y-cableado.md). Con la aplicación, abran el mapa en vivo: en el panel «Coordinación A–B» ya no debe aparecer el aviso de que A no acepta el comando.

## Escenarios del tráfico simulado (PC-07)

Solo el **administrador** y el **operador** pueden cambiarlos, en el panel «Tráfico simulado» del mapa en vivo. El visualizador y el solicitante solo miran: si envían la orden directamente, el servidor responde 403. Cada cambio queda en `CambiosConfiguracion` (categoría `Simulacion`) con el usuario responsable.

| Escenario | Qué hace |
|---|---|
| Tránsito normal | Llegan vehículos al azar a los cuatro accesos, según la intensidad |
| Sin vehículos | Saca todos los vehículos y no llegan más: todo queda en rojo (P-01) |
| Solicitudes simultáneas | Llegan 2 vehículos a cada acceso a la vez: se atienden con la fila y el desempate (P-03) |
| Congestión Este–Oeste | Llena Este y Oeste, y siguen llegando muchos vehículos: activa el corredor |
| Vía receptora llena | Llena el **Oeste de B** (o el **Este de A**) y lo mantiene lleno: activa la retención (P-06) |

Intensidades: Baja (2), Media (4), Alta (8) y Muy alta (15) vehículos por minuto en cada acceso.

- Se aplican a **B**. A la **A**, solo si el emulador está activo. Con el Arduino, los escenarios de A se arman con los carritos.
- El escenario «Ambulancia» llega con las emergencias (Fase 7), porque crear una emergencia exige su propio permiso (PC-04).

## Dónde ver el estado

- **Mapa en vivo** (página inicial desde la Fase 7): los dibujos de A y B, el panel «Coordinación A–B» y el diagrama de tiempos. Se actualizan solos cada segundo ([mapa-en-vivo.md](mapa-en-vivo.md)).
- **JSON:** `/api/estado` (A, B y la coordinación juntas), `/api/estado/a` y `/api/estado/b`. Exigen haber iniciado sesión; sin sesión responden 401.
- **En B** se ven los vehículos simulados de cada acceso. **En A, nunca**: el gemelo no dibuja vehículos inventados.

## Antes de probar: ejecutar el script `02`

1. En SQL Server Management Studio, abran `database/scripts/02_Fase6.sql`.
2. Elijan la base del proyecto en la lista desplegable (no `master`) y pulsen **Ejecutar**.
3. Comprueben:

   ```sql
   SELECT * FROM Parametros;               -- 12 filas: las 8 de antes más CORACT, CORMAX, SATUR y RETMAX
   SELECT * FROM __EFMigrationsHistory;    -- 2 filas: ..._Inicial y ..._Fase6
   ```

El script solo cambia dos restricciones (acepta el turno `Corredor` y la categoría `Simulacion`) y agrega esas 4 filas. No borra ni cambia datos. Mientras no lo ejecuten, el panel «Sistema» del mapa lo pide, y los eventos del corredor no se pueden guardar.

## Pruebas para cerrar la Fase 6A

### En Visual Studio

1. **Compilar → Recompilar solución.** En **Prueba → Explorador de pruebas → Ejecutar todas**, deben pasar todas (**236** desde la Fase 7A).
2. Ejecuten el script `02` (sección anterior).
3. Activen el emulador: clic derecho en `Semaforos_Inteligentes.Web` → **Administrar secretos de usuario**. Cambien `UsarEmulador` a `true` en la sección `Arduino` que ya tienen; no toquen lo demás. Pulsen **F5**.

### En el navegador

**1. La intersección B.**
- Entren con cualquier perfil. En el mapa, B debe decir «Virtual, datos simulados» y «Conexión: Conectado», y sus luces y vehículos cambian solos.
- Abran `/api/estado/b`: `origen` debe ser `Simulado`.

**2. Permisos del tráfico (PC-07).**
- Como **visualizador** no aparece el panel «Tráfico simulado».
- Prueben una petición directa: en el mapa en vivo abran **F12 → Consola** (si lo pide, escriban `allow pasting`), peguen esto y pulsen Enter. Debe mostrar **403**:

  ```js
  const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
  const datos = new URLSearchParams({ "Trafico.Interseccion": "B", "Trafico.Escenario": "SinVehiculos", "Trafico.LlegadasPorMinuto": "4", "__RequestVerificationToken": token });
  (await fetch("/Acciones/Trafico", { method: "POST", body: datos })).status
  ```

- Repitan la prueba como **solicitante**.

**3. Corredor Este–Oeste (con el emulador).** Entren como **operador**.
1. En «Tráfico simulado», elijan **A y B**, **Congestión Este–Oeste** y **Alta**, y pulsen «Aplicar escenario».
2. En «Coordinación A–B», los medidores de un sentido llegan a «6 de 6». Unos 4 s después, el panel dice **«Corredor Este–Oeste activo»**.
3. En A y en B, **Este y Oeste quedan en verde a la vez**, y Norte y Sur en rojo. Una banda violeta cruza la calle Este–Oeste de las dos intersecciones.
4. Pidan un turno manual en A: debe responder «rechazado: Corredor Este-Oeste activo».
5. Cuando lleguen vehículos al Norte o al Sur, a los 35 s el corredor termina y esos accesos reciben verde. Después el corredor vuelve.

**4. Retención (con el emulador).**
1. Apliquen **A**, **Tránsito normal**, **Media**.
2. Después apliquen **B**, **Vía receptora llena**.
3. Unos 3 s después, «Coordinación A–B» debe decir «Oeste de A retenido: la vía receptora (Oeste de B) está llena».
4. En A, el Oeste no recibe verde. Si tiene vehículos, a los 20 s se libera y pasa una vez.
5. Un turno manual para el Oeste de A debe responder «Acceso O retenido por coordinacion».
6. Si el Oeste de A llega a llenarse (sus 3 sensores), la retención termina y a los 4 s se activa el corredor (regla del 2026-12-06).

**5. Turno manual en B.**
- Elijan **B** en el turno manual. Para un acceso **con** vehículos, debe responder «Turno manual para … de B aceptado».
- Para uno **sin** vehículos, debe responder «… rechazado: Sin vehiculos detectados en …».

**6. Consultas en SQL Server Management Studio:**

```sql
-- Coordinación: corredor y retenciones, con su motivo
SELECT TOP 20 e.FechaUtc, e.Tipo, i.Codigo AS Interseccion, a.Orientacion AS AccesoRetenido, e.Motivo, e.Origen
FROM EventosCoordinacion e
LEFT JOIN Accesos a ON a.Id = e.AccesoId
LEFT JOIN Intersecciones i ON i.Id = a.InterseccionId
ORDER BY e.Id DESC;

-- Fases de B: siempre con Origen = 'Simulado' (también el turno 'Corredor')
SELECT TOP 20 f.FechaUtc, f.Fase, f.Turno, f.Origen
FROM EventosFase f JOIN Intersecciones i ON i.Id = f.InterseccionId
WHERE i.Codigo = 'B'
ORDER BY f.Id DESC;

-- Cambios del tráfico simulado, con quién los hizo
SELECT TOP 20 c.FechaUtc, u.NombreUsuario, c.Elemento, c.ValorAnterior, c.ValorNuevo
FROM CambiosConfiguracion c JOIN Usuarios u ON u.Id = c.UsuarioId
WHERE c.Categoria = 'Simulacion'
ORDER BY c.Id DESC;

-- Turnos manuales en A y en B
SELECT TOP 20 m.FechaUtc, u.NombreUsuario, i.Codigo AS Interseccion, a.Orientacion, m.Motivo, m.Resultado, m.DetalleResultado, m.Origen
FROM AccionesManuales m
JOIN Usuarios u ON u.Id = m.UsuarioId
JOIN Accesos a ON a.Id = m.AccesoId
JOIN Intersecciones i ON i.Id = a.InterseccionId
ORDER BY m.Id DESC;
```

Las fechas están en UTC: Santo Domingo es UTC−4.

**Al terminar:** vuelvan a poner `UsarEmulador` en `false` en los *user secrets*.

**Con el Arduino (opcional, solo el cable USB):**
- El panel de coordinación debe decir que A todavía no acepta el comando de coordinación.
- B debe seguir funcionando.
- Al Arduino no le llega ningún comando nuevo.

## Problemas comunes

| Lo que dice la aplicación | Causa | Qué hacer |
|---|---|---|
| «Coordinación en pausa: no hay datos actualizados de A» | No hay Arduino ni emulador conectados | Es lo esperado: B sigue funcionando sola |
| «A no acepta el comando de coordinación» | El Arduino tiene un firmware anterior a la Fase 6B | Suban el firmware de la Fase 6B (sección «Cargar el firmware 6B en el Mega») |
| «faltan scripts por ejecutar: 02_Fase6.sql» | No se ejecutó el script `02` | Sección «Antes de probar» |
| El formulario de tráfico no ofrece A | El emulador está apagado | Es lo esperado: con el Arduino, los escenarios se arman con los carritos |
| «rechazado: Corredor Este-Oeste activo» | El corredor está pedido o activo | Es lo esperado (regla confirmada) |
| «rechazado: Acceso O retenido por coordinacion» | El Oeste de A está retenido | Es lo esperado mientras el Oeste de B esté lleno (20 s como máximo de espera) |
