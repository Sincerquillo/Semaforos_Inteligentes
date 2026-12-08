# Usuarios y permisos (Fase 5)

Cómo entra cada persona a la aplicación, qué puede hacer cada perfil, cómo se crea el primer administrador y cómo se prueba todo (pruebas P-07 y P-08 de la sección 10 de la especificación).

## Cómo funciona

- Cada persona entra con **usuario y contraseña**. La sesión se guarda en una cookie (`SemaforosInteligentes.Sesion`) que dura 8 horas y se renueva mientras se usa la aplicación.
- Las contraseñas **nunca** se guardan: solo su *hash* (`PasswordHasher` de ASP.NET Core), en la tabla `Usuarios` (PC-11).
- **Todo exige sesión**: las páginas y también `/api/estado/a`. Solo la página de inicio de sesión (con sus estilos) se abre sin sesión.
- **El servidor comprueba el perfil en cada petición.** Ocultar un botón no basta. Si alguien envía la petición directamente, sin pasar por la página, la recibe rechazada:
  - una página prohibida lleva a «Acceso denegado»;
  - una acción (POST) o la API responden **403**, o **401** si no hay sesión.
- **En cada petición se vuelve a leer la cuenta en la base de datos.** Así, los cambios del administrador se aplican enseguida, sin esperar a que la persona salga y vuelva a entrar:
  - una cuenta **deshabilitada** pierde la sesión en su siguiente clic;
  - un **perfil cambiado** se aplica en la siguiente página que se abra.
- Si la base de datos no responde, nadie puede entrar y las sesiones abiertas se cierran: el servidor no da permisos que no puede comprobar.
- Todos los formularios llevan un **token antifalsificación**; si falta, el servidor rechaza el envío (error 400).

## Crear el primer administrador (PC-12)

La base de datos empieza sin cuentas, y ninguna contraseña va en el repositorio. El primer administrador se crea al arrancar la aplicación, con los datos que cada computadora pone en sus *user secrets*:

1. En Visual Studio, clic derecho en `Semaforos_Inteligentes.Web` → **Administrar secretos de usuario**.
2. Agreguen la sección `AdminInicial`, **sin borrar** lo que ya hay (`ConnectionStrings`, `Arduino`):

   ```json
   "AdminInicial": {
     "Usuario": "admin",
     "Contrasena": "<una contraseña de 8 a 100 caracteres>"
   }
   ```

   Recuerden la coma entre secciones del JSON.
3. Guarden y pulsen **F5**. Al arrancar, si en `Usuarios` no hay ningún administrador, la aplicación:
   - lo crea, habilitado;
   - lo anota en `CambiosConfiguracion` («Administrador inicial creado al arrancar (user secrets)»);
   - escribe en el registro: «Se creó el administrador inicial «admin».». Lo pueden ver en la ventana de consola que abre la aplicación, o en Visual Studio en **Salida** → «Mostrar salida de: **Depurar**».

   La contraseña nunca se escribe en la ventana Salida ni en el registro.
4. Entren con ese usuario.

**Después del primer inicio de sesión, se recomienda:**
- cambiar la contraseña desde **Administración → Modificar** (en su propia cuenta);
- borrar `Contrasena` de los *user secrets*, porque ya no se usa.

Mientras exista un administrador, la sección `AdminInicial` se ignora: no crea otra cuenta ni cambia contraseñas.

**Reglas de los nombres y las contraseñas:**
- **Nombre de usuario:** de 3 a 50 caracteres. Se permiten letras sin tilde, números, punto, guion y guion bajo. No se repite, aunque cambien las mayúsculas.
- **Contraseña:** de 8 a 100 caracteres.

## Perfiles y permisos

Es la tabla de la sección 8.1 de la especificación. La aplicación la muestra en **Administración → Permisos por perfil**, y sale de la misma definición que usa el servidor para autorizar (`Services/Cuentas/Permisos.cs`).

| Permiso | Administrador | Operador | Visualizador | Solicitante de emergencia |
|---|:-:|:-:|:-:|:-:|
| Ver el mapa en vivo (la página inicial y `/api/estado`, `/api/estado/a`, `/api/estado/b` y `/api/estado/luces`) | ✓ | ✓ | ✓ | ✓ |
| Ver la pantalla de emergencias | ✓ | ✓ | — | ✓ |
| Ver el rendimiento | ✓ | ✓ | ✓ | — |
| Ver el historial | ✓ | ✓ | ✓ | — |
| Administrar cuentas, perfiles y parámetros | ✓ | — | — | — |
| Pedir turnos manuales (en A y en B) | ✓ | ✓ | — | — |
| Crear solicitudes de emergencia | ✓ | — | — | ✓ |
| Rechazar solicitudes de emergencia pendientes (PC-04) | ✓ | ✓ | — | — |
| Cancelar solicitudes de emergencia: el solicitante, las suyas; el administrador, todas (7B-3, desde la Fase 7B) | ✓ | — | — | ✓ |
| Cambiar el escenario y la intensidad del tráfico simulado de B (PC-07, desde la Fase 6) | ✓ | ✓ | — | — |

Desde la Fase 7 cada pantalla usa estas reglas, también ante una petición directa (responde 403):
- **Emergencias** ([emergencias.md](emergencias.md)): la ven administrador, operador y solicitante. El escenario «Ambulancia» del tráfico de B exige además crear emergencias: en la práctica, solo el administrador.
- **Rendimiento** e **Historial** ([historial-rendimiento-y-parametros.md](historial-rendimiento-y-parametros.md)): administrador, operador y visualizador.
- **Parámetros** (dentro de Administración): solo el administrador. Cada cambio queda en `CambiosConfiguracion` con su usuario.

## Reglas de las cuentas

- Solo el administrador crea, modifica, habilita, deshabilita y elimina cuentas.
- **Las cuentas con historial no se eliminan: se deshabilitan (F0-11).**
  - Tener historial significa aparecer en algún registro: inicios o cierres de sesión, turnos manuales, solicitudes de emergencia, cambios de configuración o parámetros modificados.
  - En la lista, el botón «Eliminar» solo aparece en las cuentas sin historial. Aunque alguien envíe la orden directamente, el servidor la rechaza (y la base de datos tampoco lo permitiría).
- **Siempre queda al menos un administrador habilitado.**
- **Nadie puede cambiar su propio perfil, ni deshabilitar o eliminar su propia cuenta.** Sí puede cambiar su propia contraseña.
- **Cada cambio queda en `CambiosConfiguracion`** (categoría `Usuario`), con:
  - el administrador responsable;
  - el valor anterior y el nuevo;
  - la fecha, en UTC.

  Un cambio de contraseña se anota como «Contraseña cambiada», **sin** la contraseña.
- **Cada inicio y cierre de sesión queda en `EventosSesion`.**
- **Mensajes al iniciar sesión:**
  - «Usuario o contraseña incorrectos.» es el mismo mensaje si la cuenta no existe o si la contraseña está mal: así no se puede averiguar qué cuentas existen;
  - «La cuenta está deshabilitada…» solo aparece si la contraseña es correcta.

## Turno manual

Desde la Fase 7, el panel **«Turno manual»** está en el mapa en vivo, a la derecha (en celular, debajo del mapa). Solo lo ven el administrador y el operador. También se puede elegir el acceso tocando su semáforo en el mapa ([mapa-en-vivo.md](mapa-en-vivo.md)).

Al pedir un turno manual (sección 8.4):

1. El servidor comprueba el permiso y valida los datos: intersección A o B, un acceso válido y un motivo de 3 a 200 caracteres.
2. **Registra la orden en `AccionesManuales`:** quién, qué acceso, el motivo, el estado de la intersección en ese momento, la hora (UTC) y el origen (`Real`, `Emulado` o, en B, `Simulado`). Si no puede guardarla, **no la envía**: toda orden manual queda en el historial.
3. Envía `M,X` al controlador (el Arduino, el emulador o, en B, el simulador). Siempre es un comando armado por el servidor, nunca el texto que escribió la persona.
4. Guarda el resultado:
   - `Aceptada`;
   - `Rechazada`, con el motivo que dio el controlador;
   - `SinRespuesta`, si el controlador no respondió a tiempo;
   - `Rechazada`, con «No hay conexión con el controlador: la orden no se envió.», si no hay conexión.

El controlador decide cuándo dar el verde. Respeta el verde mínimo, el amarillo, el despeje y los 5 s entre órdenes. Además, **rechaza la orden si el acceso no tiene vehículos detectados** (F0-4).

> **Con la maqueta sin sensores conectados**, el Arduino rechaza todos los turnos manuales con «Sin vehiculos detectados en N». Es lo correcto: el firmware lee los sensores con `INPUT_PULLUP`, así que un sensor desconectado se lee como «sin vehículo». Sirve para probar el camino completo (página → servidor → Arduino → base de datos), pero **no** prueba las luces ni los sensores.

## Pruebas para cerrar la Fase 5

### Desde Visual Studio

1. **Compilar → Recompilar solución:** 0 errores.
2. **Prueba → Explorador de pruebas → Ejecutar todas las pruebas:** deben pasar todas (**236** desde la Fase 7A). Las de esta fase están en:
   - `SeguridadTests` (P-07);
   - `AdministracionTests` (P-08);
   - `CuentasTests`.

   Usan una base de datos **en memoria**: no tocan su SQL Server ni abren el puerto COM.
3. Configuren `AdminInicial` (sección «Crear el primer administrador») y pulsen **F5**. En la consola de la aplicación o en **Salida → Depurar**, busquen «Se creó el administrador inicial».

### Desde el navegador

**Preparación:**
- Entren como administrador.
- En **Administración → Crear cuenta**, creen una cuenta de cada perfil; por ejemplo, `operador1`, `visor1` y `solicitante1`.
- Para tener dos sesiones a la vez, usen una **ventana privada** (o InPrivate) para la segunda cuenta: cada ventana privada tiene sus propias cookies.

**P-08 — crear, modificar y deshabilitar una cuenta:**

1. Como administrador, creen `visor1` con el perfil Visualizador. En la lista debe aparecer «Habilitada», con historial «No».
2. En una ventana privada, entren como `visor1`. Arriba debe decir «visor1 (Visualizador)». No debe aparecer el menú «Administración» ni el panel «Turno manual».
3. Como administrador, **Modificar** `visor1` → perfil **Operador** → Guardar. En la ventana de `visor1`, recarguen la página: debe decir «visor1 (Operador)» y mostrar el panel «Turno manual», **sin volver a entrar**.
4. Como administrador, **Deshabilitar** `visor1`. En la ventana de `visor1`, recarguen: vuelve a la página de inicio de sesión. Si intentan entrar, aparece «La cuenta está deshabilitada…».
5. Como administrador, la cuenta `visor1` ya **no** muestra «Eliminar», porque tiene historial (inició sesión). Vuelvan a **Habilitar** la cuenta.
6. Creen `borrar1` y, sin entrar nunca con ella, pulsen **Eliminar**: «Se eliminó la cuenta «borrar1».».
7. Abran **Modificar** en su propia cuenta: solo se puede cambiar la contraseña, no el perfil ni el estado.
8. Comprueben en SQL Server que todo quedó registrado (consultas más abajo).

**P-07 — el servidor rechaza lo que el perfil no permite:**

1. Como `visor1`, otra vez con el perfil Visualizador, escriban en la barra de direcciones `https://localhost:7215/Administracion/Usuarios`: debe llevar a «Acceso denegado».
2. **Petición directa**, saltándose la página. Como Visualizador, en la página inicial abran las herramientas de desarrollo (**F12 → Consola**). Si el navegador pide confirmar antes de pegar código, escriban lo que indica (por ejemplo, `allow pasting`). Peguen esto y pulsen Enter:

   ```js
   const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
   const datos = new URLSearchParams({
     "TurnoManual.Interseccion": "A",
     "TurnoManual.Acceso": "Norte",
     "TurnoManual.Motivo": "Peticion directa",
     "__RequestVerificationToken": token
   });
   (await fetch("/Acciones/TurnoManual", { method: "POST", body: datos })).status
   ```

   Debe mostrar **403**, y en `AccionesManuales` no debe aparecer ninguna fila nueva.
3. Repitan el punto 2 como `solicitante1`: también **403**.
4. En una ventana privada, sin iniciar sesión, abran `https://localhost:7215/api/estado/a`: debe responder **401** (el navegador muestra una página de error).

**Turno manual con el Arduino conectado (sin sensores):**

1. Con el Arduino conectado (COM5, como en la Fase 4), esperen a que en el mapa, debajo de A, diga «Conexión: Conectado».
2. Como `operador1`: acceso **Norte**, motivo «Prueba Fase 5» → **Pedir turno manual**.
3. Debe aparecer: «Turno manual para Norte rechazado: Sin vehiculos detectados en N». Es lo esperado sin sensores (ver el recuadro de la sección anterior).
4. En SQL Server, la fila de `AccionesManuales` debe tener `Resultado = 'Rechazada'` y `Origen = 'Real'`.

Si el Arduino está desconectado, el mensaje es «…rechazado: No hay conexión con el controlador: la orden no se envió.», y la orden igual queda registrada.

### Consultas para SQL Server Management Studio

Son de solo lectura. Las fechas están en UTC (Santo Domingo es UTC−4).

```sql
-- Cuentas (no hay contraseñas: solo su hash, que no hace falta mirar)
SELECT Id, NombreUsuario, Perfil, Habilitado FROM Usuarios ORDER BY NombreUsuario;

-- Inicios y cierres de sesión
SELECT TOP 20 e.FechaUtc, u.NombreUsuario, e.Tipo
FROM EventosSesion e
JOIN Usuarios u ON u.Id = e.UsuarioId
ORDER BY e.Id DESC;

-- Cambios en las cuentas, con el administrador responsable
SELECT TOP 20 c.FechaUtc, c.Elemento AS Cuenta, c.Detalle, c.ValorAnterior, c.ValorNuevo,
       u.NombreUsuario AS Responsable
FROM CambiosConfiguracion c
JOIN Usuarios u ON u.Id = c.UsuarioId
WHERE c.Categoria = 'Usuario'
ORDER BY c.Id DESC;

-- Turnos manuales
SELECT TOP 20 a.FechaUtc, u.NombreUsuario, i.Codigo AS Interseccion, ac.Orientacion AS Acceso,
       a.Motivo, a.Resultado, a.DetalleResultado, a.Origen, a.EstadoPrevio
FROM AccionesManuales a
JOIN Usuarios u ON u.Id = a.UsuarioId
JOIN Accesos ac ON ac.Id = a.AccesoId
JOIN Intersecciones i ON i.Id = ac.InterseccionId
ORDER BY a.Id DESC;
```

## Problemas comunes

| Lo que pasa | Causa | Qué hacer |
|---|---|---|
| La página de inicio de sesión dice «Todavía no hay cuentas» | Falta `AdminInicial` en los *user secrets* | Sección «Crear el primer administrador» |
| En el registro (consola o Salida → Depurar): «No se pudo crear el administrador inicial: …» | El nombre o la contraseña no cumplen las reglas | Corríjanlos en los *user secrets* y reinicien (Shift+F5 y F5) |
| «No se pudo conectar con la base de datos…» al entrar | SQL Server no responde | Revisen la cadena de conexión ([database/README.md](../database/README.md)) |
| La sesión se cierra sola | Un administrador deshabilitó la cuenta, la base de datos dejó de responder o pasaron 8 horas sin usar la aplicación | Vuelvan a entrar |
| «Acceso denegado» | El perfil no tiene ese permiso | Es lo esperado; si hace falta, un administrador puede cambiar el perfil |
| Error 400 al enviar un formulario | El token antifalsificación venció; por ejemplo, la página llevaba mucho tiempo abierta o la sesión se cerró en otra pestaña | Recarguen la página y vuelvan a enviar |
