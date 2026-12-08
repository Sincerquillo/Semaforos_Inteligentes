// Rendimiento (Fase 7C): globo con el valor al pasar el mouse o al enfocar una marca
// (barra, columna o celda del mapa de calor). Solo complementa: cada valor también está
// escrito en la gráfica o en su tabla. El texto se pone con textContent.
(() => {
    "use strict";
    const burbuja = document.createElement("div");
    burbuja.className = "burbuja-grafica";
    burbuja.hidden = true;
    const valor = document.createElement("strong");
    const etiqueta = document.createElement("span");
    burbuja.append(valor, etiqueta);
    document.body.append(burbuja);

    function mostrar(marca, x, y) {
        const [texto, detalle] = (marca.dataset.tip || "").split("|");
        valor.textContent = texto;
        etiqueta.textContent = detalle ?? "";
        burbuja.hidden = false;
        const ancho = burbuja.offsetWidth;
        const izquierda = Math.max(8, Math.min(window.innerWidth - ancho - 8, x + 14));
        burbuja.style.left = `${izquierda + window.scrollX}px`;
        burbuja.style.top = `${y + window.scrollY + 16}px`;
    }

    function ocultar() { burbuja.hidden = true; }

    document.addEventListener("pointermove", evento => {
        const marca = evento.target instanceof Element ? evento.target.closest("[data-tip]") : null;
        if (marca) mostrar(marca, evento.clientX, evento.clientY); else ocultar();
    });
    document.addEventListener("focusin", evento => {
        const marca = evento.target instanceof Element ? evento.target.closest("[data-tip]") : null;
        if (!marca) return;
        const caja = marca.getBoundingClientRect();
        mostrar(marca, caja.left + caja.width / 2, caja.top);
    });
    document.addEventListener("focusout", ocultar);
    document.addEventListener("keydown", evento => { if (evento.key === "Escape") ocultar(); });
})();
