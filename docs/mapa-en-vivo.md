# Mapa en vivo (Fase 7A)

Desde la Fase 7, la página inicial es el **mapa en vivo** (sección 8.3 de la especificación). Lo ven los cuatro perfiles. Se actualiza solo cada segundo; no hace falta recargar.

## Qué muestra

**Los dibujos de A y B.** B está al este de A, y la **vía compartida** las une. En una pantalla ancha se ven lado a lado; en un celular, una debajo de la otra.

| En el dibujo | Qué significa |
|---|---|
| Semáforo con rojo, amarillo y verde | La luz de cada acceso. Los colores van siempre en el mismo orden, así que se distinguen también por la posición |
| Semáforo vacío y el aviso «Sin datos actualizados» | No hay conexión o los datos tienen más de 3 s. **Nunca** se dejan a la vista luces que podrían no ser reales (sección 3) |
| Rectángulos celestes en el carril | Los sensores S1, S2 y S3 (S1 es el más cercano a la línea de pare). Relleno = detecta |
| Rectángulos grises (solo en B) | Vehículos simulados que esperan. En A **nunca** se dibujan vehículos: la maqueta solo informa sensores |
| Círculo con un número junto a un semáforo | El lugar de ese acceso en la fila de espera |
| Banda violeta en la calle Este–Oeste | Corredor Este–Oeste. La línea de puntos se mueve en el sentido del tránsito, salvo que la computadora tenga activada la opción de reducir el movimiento |
| Carril con «Retenido» en violeta | Retención por la vía receptora llena |
| Centro de la intersección | La fase y los segundos que lleva |

**Debajo de cada dibujo:**
- la conexión y la fase (por ejemplo, «Verde para Este y Oeste (corredor), 12 s»);
- la fila y la coordinación;
- la emergencia o el turno manual en curso, si hay;
- el escenario de tráfico, en B, o en A si está emulada.

**Panel «Coordinación A–B»:**
- el estado y su explicación;
- dos medidores con cuántos de los 6 sensores de cada sentido están activos, y desde cuándo están todos llenos;
- las reglas con los tiempos vigentes.

**Diagrama de tiempos:** las luces de cada acceso de A y B en los últimos 2 minutos.
- Además del color, la **altura** dice cuál es la luz: verde, barra alta; amarillo, mediana; rojo, baja. Así se lee aunque la persona no distinga bien el rojo del verde.
- Los espacios vacíos son tiempos **sin datos**.
- Al pasar el mouse por una barra se ve su duración y su horario.
- En **«Ver los cambios en una tabla»** está cada cambio con su hora.

**Panel «Sistema»:** puerto, velocidad, emulador y estado de la base de datos, con los scripts que falten.

**Paneles para el administrador y el operador:**
- **Turno manual:** intersección, acceso y motivo. Al tocar un semáforo del mapa, se eligen su intersección y su acceso, y el cursor pasa al motivo. Con el teclado: Tab hasta el semáforo y Enter.
- **Tráfico simulado:** escenario e intensidad (ver [interseccion-b-y-coordinacion.md](interseccion-b-y-coordinacion.md)).

**Tema claro u oscuro:** el botón de la barra superior lo cambia, y el navegador lo recuerda. La primera vez se usa el del sistema operativo.
- El tema oscuro imita la pantalla de una sala de control.
- El claro, un plano de ingeniería.
- Rojo, amarillo y verde se usan solo para las luces.

## Datos que usa

- `GET /api/estado`: A, B y la coordinación.
- `GET /api/estado/luces?segundos=120`: los cambios de luz recientes de A y B, que el servidor guarda en memoria durante 3 minutos. No se leen de la base de datos.

Los dos exigen sesión. Solo leen: las órdenes van por los formularios, que valida el servidor.

## Pruebas para cerrar la Fase 7A

### En Visual Studio

1. **Compilar → Recompilar solución:** 0 errores. En el **Explorador de pruebas** deben pasar **236**.
2. Activen el emulador (en los *user secrets*, `UsarEmulador` en `true`) y pulsen **F5**.

### En el navegador

1. **Cada perfil** (admin, operador, visualizador y solicitante):
   - todos ven los dos dibujos, la coordinación, el diagrama y el sistema;
   - solo el administrador y el operador ven «Turno manual» y «Tráfico simulado».
2. **Corredor:** como operador, apliquen **A y B · Congestión Este–Oeste · Alta**. En unos segundos, la banda violeta cruza A, la vía compartida y B, con Este y Oeste en verde. En el diagrama, las barras verdes de Este y Oeste empiezan juntas.
3. **Elegir el acceso tocando el semáforo:** toquen el semáforo Sur de B. El formulario debe quedar con **B** y **Sur**, y el cursor en el motivo.
4. **Sin datos:** con el emulador funcionando, detengan la aplicación (Shift+F5) con la página abierta. En 1 o 2 s, la página dice «No se pudo consultar el estado» y los semáforos de A y B quedan vacíos.
5. **Tema:** pulsen «Usar tema oscuro» y recarguen: el tema se mantiene.
6. **Celular:** en el navegador, abran **F12** y activen el modo de dispositivo (**Ctrl+Shift+M**), por ejemplo con un iPhone o un Galaxy. A y B deben verse una debajo de la otra, con el menú plegado. Con un celular real no se puede probar todavía, porque la aplicación solo escucha en `localhost`.
7. **Con el Arduino** (opcional, solo el cable USB):
   - A dice «Maqueta (Arduino)» y sus luces están en rojo, porque no hay sensores;
   - al desconectar el USB, los semáforos de A quedan vacíos;
   - en el diagrama aparece un espacio sin datos.

Al terminar, vuelvan `UsarEmulador` a `false`.

## El resto de la Fase 7 (2026-12-06)

- **7B — Emergencias:** [emergencias.md](emergencias.md).
- **7C — Historial, rendimiento y parámetros:** [historial-rendimiento-y-parametros.md](historial-rendimiento-y-parametros.md).
- Cambios en el mapa desde la 7A:
  - el menú tiene cinco opciones y se pliega por debajo de 1200 px;
  - las horas están en formato de 24 horas;
  - el administrador ve el escenario «Ambulancia» de B en «Tráfico simulado».
- Desde la Fase 7C, el Explorador de pruebas debe mostrar **324** pruebas (eran 236 en la 7A).
