// Pantalla de emergencias (Fase 7B): vuelve a pedir la lista cada 2 segundos para mostrar
// cómo avanza cada solicitud (en espera, enviada, en verde, atendida). Los botones y sus
// permisos los arma el servidor; aquí solo se reemplaza el HTML cuando cambió.
(() => {
    "use strict";
    const contenedor = document.getElementById("lista-emergencias");
    const estado = document.getElementById("estado-lista");
    if (!contenedor || !estado) return;
    const url = contenedor.dataset.url;

    // El token antifalsificación cambia en cada respuesta: no cuenta como cambio de la lista.
    const firma = html => html.replace(/name="__RequestVerificationToken" type="hidden" value="[^"]*"/g, "");
    let ultima = null;

    async function actualizar() {
        // No se reemplaza la lista mientras alguien está usando uno de sus botones.
        if (contenedor.contains(document.activeElement)) return;
        try {
            const respuesta = await fetch(url, { cache: "no-store", headers: { "X-Requested-With": "fetch" } });
            if (respuesta.redirected || respuesta.status === 401 || respuesta.status === 403) {
                estado.textContent = "La sesión terminó: vuelvan a iniciar sesión para ver la lista actualizada.";
                return;
            }
            if (!respuesta.ok) throw new Error(`HTTP ${respuesta.status}`);
            const html = await respuesta.text();
            const nueva = firma(html);
            if (nueva !== ultima) {
                contenedor.innerHTML = html;
                ultima = nueva;
            }
            const hora = new Date().toLocaleTimeString("es-DO", { hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23" });
            estado.textContent = `Actualizada a las ${hora}.`;
        } catch {
            estado.textContent = "No se pudo actualizar la lista; se vuelve a intentar en unos segundos.";
        }
    }

    setInterval(actualizar, 2000);
})();
