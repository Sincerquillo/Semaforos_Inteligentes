// Mapa en vivo (Fase 7). Cada segundo consulta el estado de A, B y la coordinación
// (GET /api/estado) y las luces recientes (GET /api/estado/luces), y actualiza los
// dibujos, los datos de cada intersección, el panel de coordinación y el diagrama de
// tiempos. Solo lee: las órdenes van por los formularios, que valida el servidor.
// Si no hay datos actualizados, los semáforos se dibujan vacíos: nunca se dejan a la
// vista luces que podrían no ser reales (sección 3).
(() => {
    "use strict";

    if (!document.getElementById("dibujo-a")) return;

    const ACCESOS = ["Norte", "Sur", "Este", "Oeste"];
    const VENTANA_S = 120;
    const POSICIONES_VEHICULO = [18, 44, 70, 96, 122, 148];   // distancia a la línea de pare
    const ALTURA_TRAMO = { Verde: 12, Amarillo: 8, Rojo: 4 };   // la altura también dice el color
    const SVG = "http://www.w3.org/2000/svg";
    // 24 horas, como en las tablas del servidor (historial, emergencias).
    const formatoHora = new Intl.DateTimeFormat("es-DO", { hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23" });
    const formatoNumero = new Intl.NumberFormat("es-DO", { maximumFractionDigits: 1 });

    const $ = (id) => document.getElementById(id);
    const fecha = (iso) => Date.parse(iso.replace(/(\.\d{3})\d+/, "$1"));
    const segundosEnteros = (ms) => `${Math.floor(ms / 1000)} s`;

    function poner(id, texto) {
        const elemento = $(id);
        if (elemento && elemento.textContent !== texto) elemento.textContent = texto;
    }

    function crear(etiqueta, clase, texto) {
        const elemento = document.createElement(etiqueta);
        if (clase) elemento.className = clase;
        if (texto !== undefined) elemento.textContent = texto;
        return elemento;
    }

    function crearSvg(etiqueta, atributos, texto) {
        const elemento = document.createElementNS(SVG, etiqueta);
        for (const [nombre, valor] of Object.entries(atributos)) elemento.setAttribute(nombre, String(valor));
        if (texto !== undefined) elemento.textContent = texto;
        return elemento;
    }

    // ------------------------------------------------------------------
    // Textos (los mismos nombres que usa el servidor)
    // ------------------------------------------------------------------

    const textoConexion = (conexion) => ({
        PuertoSinConfigurar: "Puerto sin configurar",
        SinConexion: "Sin conexión",
        Conectando: "Conectando…",
        Iniciando: "Iniciando…",
    })[conexion] ?? conexion;

    function textoFase(c) {
        const turno = { Manual: " (turno manual)", Emergencia: " (emergencia)", Corredor: " (corredor)" }[c.turno] ?? "";
        switch (c.fase) {
            case "Reposo": return "Reposo: todo en rojo";
            case "Despeje": return `Despeje: todo en rojo, ${segundosEnteros(c.tiempoEnFaseMs)}`;
            case "Verde":
            case "Amarillo": {
                const quien = c.activo ?? (c.turno === "Corredor" ? "Este y Oeste" : "nadie");
                return `${c.fase} para ${quien}${turno}, ${segundosEnteros(c.tiempoEnFaseMs)}`;
            }
            default: return c.fase;
        }
    }

    function textoCoordinacion(c) {
        if (!c) return "Sin datos";
        if (!c.coordinacion) return "Sin el comando de coordinación (firmware anterior a la Fase 6B)";
        if (c.coordinacion.corredor) return "Corredor Este–Oeste pedido";
        if (c.coordinacion.retenidos.length) return "Retenido: " + c.coordinacion.retenidos.join(", ");
        return "Sin coordinación";
    }

    function describir(vista) {
        const c = vista.controlador;
        if (!c) return `Intersección ${vista.interseccion}: sin datos actualizados.`;
        const luces = c.accesos.map((a) => `${a.acceso} ${a.luz.toLowerCase()}, ${a.ocupacion} de 3 sensores`).join("; ");
        return `Intersección ${vista.interseccion}. ${textoFase(c)}. ${luces}.`;
    }

    // ------------------------------------------------------------------
    // Dibujo de cada intersección
    // ------------------------------------------------------------------

    function dibujarVehiculos(grupo, acceso, cantidad) {
        cantidad = Math.min(cantidad, POSICIONES_VEHICULO.length);
        if (grupo.childElementCount === cantidad) return;
        const vehiculos = POSICIONES_VEHICULO.slice(0, cantidad).map((d) => {
            const [x, y, w, h] = {
                Norte: [173, 158 - d - 9, 14, 18],
                Sur: [213, 242 + d - 9, 14, 18],
                Este: [242 + d - 9, 173, 18, 14],
                Oeste: [158 - d - 9, 213, 18, 14],
            }[acceso];
            return crearSvg("rect", { class: "vehiculo", x, y, width: w, height: h, rx: 3 });
        });
        grupo.replaceChildren(...vehiculos);
    }

    function dibujar(vista, coordinacion) {
        const svg = $(`dibujo-${vista.interseccion.toLowerCase()}`);
        const c = vista.controlador;
        svg.classList.toggle("sin-datos", !c);

        const corredor = !!c && (c.turno === "Corredor" || c.coordinacion?.corredor === true);
        const sentido = coordinacion.corredor?.sentido;
        svg.classList.toggle("con-corredor", corredor);
        svg.classList.toggle("hacia-el-este", corredor && sentido === "Oeste → Este");
        svg.classList.toggle("hacia-el-oeste", corredor && sentido === "Este → Oeste");

        ACCESOS.forEach((acceso, i) => {
            const datos = c?.accesos[i];
            const cabeza = svg.querySelector(`.cabeza[data-acceso="${acceso}"]`);
            cabeza.classList.remove("luz-Rojo", "luz-Amarillo", "luz-Verde");
            if (datos) cabeza.classList.add(`luz-${datos.luz}`);

            svg.querySelectorAll(`.detector[data-acceso="${acceso}"]`)
                .forEach((detector, s) => detector.classList.toggle("activo", !!datos?.sensores[s]));

            const vehiculos = svg.querySelector(`.vehiculos[data-acceso="${acceso}"]`);
            if (vehiculos) dibujarVehiculos(vehiculos, acceso, c && vista.vehiculos ? vista.vehiculos[i] : 0);

            const lugar = c ? c.fila.indexOf(acceso) : -1;
            const insignia = svg.querySelector(`.posicion-fila[data-acceso="${acceso}"]`);
            insignia.classList.toggle("visible", lugar >= 0);
            if (lugar >= 0) insignia.querySelector("text").textContent = String(lugar + 1);

            svg.querySelector(`.retencion[data-acceso="${acceso}"]`)
                .classList.toggle("visible", !!c?.coordinacion?.retenidos.includes(acceso));
        });

        svg.querySelector(".texto-fase").textContent = c ? c.fase : "";
        svg.querySelector(".texto-tiempo").textContent = c ? segundosEnteros(c.tiempoEnFaseMs) : "";
        svg.querySelector("desc").textContent = describir(vista);
    }

    function mostrarDato(id, valor) {
        const contenedor = $(`dato-${id}`);
        if (!contenedor) return;
        contenedor.hidden = !valor;
        if (valor) poner(id, valor);
    }

    function mostrarDatos(vista) {
        const p = vista.interseccion.toLowerCase();
        const c = vista.controlador;
        poner(`conexion-${p}`, textoConexion(vista.conexion));
        poner(`fase-${p}`, c ? textoFase(c) : "Sin datos actualizados");
        poner(`fila-${p}`, c ? (c.fila.length ? c.fila.join(", ") : "Vacía") : "Sin datos");
        poner(`coordinacion-${p}`, textoCoordinacion(c));
        mostrarDato(`emergencia-${p}`, c?.emergencia);
        mostrarDato(`manual-${p}`, c?.manual);
        mostrarDato(`trafico-${p}`, vista.trafico ? `${vista.trafico.nombre}, intensidad ${vista.trafico.intensidad}` : null);
        poner(`detalle-${p}`, c ? "" : vista.detalle);
        if (p === "a") {
            poner("origen-a", vista.origen === "Emulado" ? "Emulador de la maqueta" : "Maqueta (Arduino)");
        }
    }

    // ------------------------------------------------------------------
    // Coordinación A–B
    // ------------------------------------------------------------------

    function mostrarCoordinacion(k) {
        poner("coordinacion-estado", {
            Corredor: "Corredor Este–Oeste activo",
            Retencion: "Retención activa",
            Normal: "Sin coordinación activa",
        }[k.estado] ?? "En pausa");
        poner("coordinacion-detalle", k.detalle);

        const bloques = k.sentidos.map((s) => {
            const bloque = crear("div", "sentido");
            const nombre = crear("div", "sentido-nombre");
            const hacia = s.sentido === "Oeste → Este" ? "Hacia el este" : "Hacia el oeste";
            nombre.append(crear("span", null, `${hacia}: ${s.accesos}`), crear("span", null, `${s.sensoresActivos} de 6`));
            const medidor = crear("div", "medidor");
            medidor.setAttribute("role", "img");
            medidor.setAttribute("aria-label", `${s.sensoresActivos} de 6 sensores activos`);
            for (let i = 0; i < 6; i++) medidor.append(crear("span", i < s.sensoresActivos ? "activo" : null));
            bloque.append(nombre, medidor);
            if (s.segundosLlenos != null) {
                bloque.append(crear("div", "small text-body-secondary", `Los 6 llenos hace ${formatoNumero.format(s.segundosLlenos)} s`));
            }
            return bloque;
        });
        $("coordinacion-sentidos").replaceChildren(...bloques);
        $("via-compartida").classList.toggle("con-corredor", k.estado === "Corredor");
    }

    // ------------------------------------------------------------------
    // Diagrama de tiempos y su tabla
    // ------------------------------------------------------------------

    // Tramos de una misma luz para un acceso, de "desde" a "hasta" (luz null = sin datos).
    function tramos(vista, acceso, indice, desde, hasta) {
        const lista = [];
        let inicio = desde;
        let luz = vista.iniciales[indice];
        for (const cambio of vista.cambios) {
            if (cambio.acceso !== acceso) continue;
            const t = fecha(cambio.utc);
            lista.push({ desde: inicio, hasta: t, luz });
            inicio = t;
            luz = cambio.luz;
        }
        let fin = hasta;
        if (!vista.datosActualizados) {
            const ultimo = vista.ultimoMensajeUtc ? fecha(vista.ultimoMensajeUtc) : desde;
            fin = Math.max(inicio, Math.min(hasta, ultimo));
        }
        lista.push({ desde: inicio, hasta: fin, luz });
        if (fin < hasta) lista.push({ desde: fin, hasta, luz: null });
        return lista;
    }

    function dibujarDiagrama(luces) {
        const izquierda = 92, derecha = 632, altoFila = 18;
        const desde = fecha(luces.a.desdeUtc);
        const hasta = fecha(luces.a.hastaUtc);
        const x = (t) => izquierda + ((t - desde) / (hasta - desde)) * (derecha - izquierda);
        const hijos = [];
        let y = 4;

        for (const vista of [luces.a, luces.b]) {
            hijos.push(crearSvg("text", { class: "grupo-nombre", x: 0, y: y + 8 }, `Intersección ${vista.interseccion}`));
            y += 18;
            ACCESOS.forEach((acceso, i) => {
                const base = y + altoFila - 3;
                hijos.push(crearSvg("text", { class: "fila-nombre", x: 12, y: y + altoFila / 2 }, acceso));
                hijos.push(crearSvg("line", { class: "base", x1: izquierda, y1: base + 0.5, x2: derecha, y2: base + 0.5 }));
                for (const tramo of tramos(vista, acceso, i, desde, hasta)) {
                    if (!tramo.luz) continue;   // sin datos: queda el espacio vacío
                    const x1 = x(tramo.desde) + 1;
                    const x2 = x(tramo.hasta) - 1;
                    if (x2 - x1 < 0.5) continue;
                    const alto = ALTURA_TRAMO[tramo.luz];
                    const rect = crearSvg("rect", { class: `tramo-${tramo.luz}`, x: x1, y: base - alto, width: x2 - x1, height: alto, rx: 2 });
                    const duracion = formatoNumero.format(Math.round((tramo.hasta - tramo.desde) / 100) / 10);
                    rect.append(crearSvg("title", {},
                        `${vista.interseccion} ${acceso}: ${tramo.luz.toLowerCase()} durante ${duracion} s ` +
                        `(de ${formatoHora.format(tramo.desde)} a ${formatoHora.format(tramo.hasta)})`));
                    hijos.push(rect);
                }
                y += altoFila;
            });
            y += 10;
        }

        for (let s = VENTANA_S; s >= 0; s -= 30) {
            // «ahora» se alinea a la derecha para que no se corte en el borde.
            const atributos = { class: "marca-tiempo", x: x(hasta - s * 1000), y: y + 6 };
            if (s === 0) atributos["text-anchor"] = "end";
            hijos.push(crearSvg("text", atributos, s === 0 ? "ahora" : `−${s} s`));
        }
        $("diagrama-tiempos").replaceChildren(...hijos);
    }

    function llenarTabla(luces) {
        const filas = [];
        for (const vista of [luces.a, luces.b]) {
            for (const cambio of vista.cambios) {
                filas.push({ t: fecha(cambio.utc), interseccion: vista.interseccion, acceso: cambio.acceso, luz: cambio.luz ?? "Sin datos" });
            }
        }
        filas.sort((p, q) => q.t - p.t);
        const cuerpo = document.querySelector("#tabla-cambios tbody");
        if (!filas.length) {
            const fila = crear("tr");
            const celda = crear("td", "text-body-secondary", "No hubo cambios de luz en los últimos 2 minutos.");
            celda.colSpan = 4;
            fila.append(celda);
            cuerpo.replaceChildren(fila);
            return;
        }
        cuerpo.replaceChildren(...filas.slice(0, 300).map((f) => {
            const fila = crear("tr");
            fila.append(crear("td", null, formatoHora.format(f.t)), crear("td", null, f.interseccion),
                crear("td", null, f.acceso), crear("td", null, f.luz));
            return fila;
        }));
    }

    // ------------------------------------------------------------------
    // Elegir el acceso del turno manual tocando su semáforo
    // ------------------------------------------------------------------

    if ($("form-turno-manual")) {
        for (const letra of ["A", "B"]) {
            const svg = $(`dibujo-${letra.toLowerCase()}`);
            svg.setAttribute("role", "group");   // con botones adentro, el dibujo deja de ser una imagen
            svg.querySelectorAll(".cabeza").forEach((cabeza) => {
                const acceso = cabeza.dataset.acceso;
                cabeza.classList.add("elegible");
                cabeza.setAttribute("tabindex", "0");
                cabeza.setAttribute("role", "button");
                cabeza.setAttribute("aria-label", `Elegir ${acceso} de ${letra} para el turno manual`);
                const elegir = () => {
                    $("TurnoManual_Interseccion").value = letra;
                    $("TurnoManual_Acceso").value = String(ACCESOS.indexOf(acceso));
                    $("TurnoManual_Motivo").focus();
                };
                cabeza.addEventListener("click", elegir);
                cabeza.addEventListener("keydown", (evento) => {
                    if (evento.key === "Enter" || evento.key === " ") {
                        evento.preventDefault();
                        elegir();
                    }
                });
            });
        }
    }

    // ------------------------------------------------------------------
    // Consulta cada segundo
    // ------------------------------------------------------------------

    const detallesTabla = $("tabla-cambios").closest("details");
    let ultimasLuces = null;
    let consultando = false;

    detallesTabla.addEventListener("toggle", () => {
        if (detallesTabla.open && ultimasLuces) llenarTabla(ultimasLuces);
    });

    function marcarSinDatos() {
        document.querySelectorAll(".dibujo-interseccion").forEach((svg) => svg.classList.add("sin-datos"));
    }

    async function actualizar() {
        if (consultando) return;
        consultando = true;
        try {
            const opciones = { headers: { Accept: "application/json" }, cache: "no-store" };
            const [estado, luces] = await Promise.all([
                fetch("/api/estado", opciones),
                fetch(`/api/estado/luces?segundos=${VENTANA_S}`, opciones),
            ]);
            if (estado.status === 401 || luces.status === 401) {
                marcarSinDatos();
                poner("estado-actualizacion", "La sesión terminó: vuelvan a iniciar sesión.");
                return;
            }
            if (!estado.ok || !luces.ok) throw new Error(`HTTP ${estado.status} / ${luces.status}`);
            const general = await estado.json();
            ultimasLuces = await luces.json();

            for (const vista of [general.a, general.b]) {
                dibujar(vista, general.coordinacion);
                mostrarDatos(vista);
            }
            mostrarCoordinacion(general.coordinacion);
            dibujarDiagrama(ultimasLuces);
            if (detallesTabla.open) llenarTabla(ultimasLuces);
            poner("estado-actualizacion", "Actualizado a las " + formatoHora.format(new Date()));
        } catch {
            marcarSinDatos();
            poner("estado-actualizacion", "No se pudo consultar el estado; se vuelve a intentar cada segundo.");
        } finally {
            consultando = false;
        }
    }

    actualizar();
    setInterval(actualizar, 1000);
})();
