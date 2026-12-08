// Historial (Fase 7C): «Copiar como CSV» pide al servidor el mismo CSV que «Descargar CSV»
// y lo copia al portapapeles, como en el prototipo.
(() => {
    "use strict";
    const boton = document.getElementById("copiar-csv");
    const resumen = document.getElementById("resumen-historial");
    if (!boton || !resumen) return;
    const textoOriginal = boton.textContent;

    boton.addEventListener("click", async () => {
        boton.disabled = true;
        try {
            const respuesta = await fetch(boton.dataset.url, { cache: "no-store" });
            if (!respuesta.ok || respuesta.redirected) throw new Error(`HTTP ${respuesta.status}`);
            const csv = (await respuesta.text()).replace(/^﻿/, "");
            await navigator.clipboard.writeText(csv);
            boton.textContent = "Copiado";
        } catch {
            // Sin permiso para el portapapeles (por ejemplo, fuera de https): queda la descarga.
            boton.textContent = "No se pudo copiar: usen «Descargar CSV»";
        } finally {
            setTimeout(() => { boton.textContent = textoOriginal; boton.disabled = false; }, 2500);
        }
    });
})();
