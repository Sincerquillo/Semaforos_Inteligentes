// JavaScript común a todas las páginas.

// Tema claro u oscuro (Fase 7). La elección se recuerda en este navegador; la primera
// vez se usa el tema del sistema (lo decide el script del <head> de _Layout).
(() => {
    "use strict";
    const boton = document.getElementById("cambiar-tema");
    if (!boton) return;
    const raiz = document.documentElement;

    const actualizar = () => {
        boton.textContent = raiz.dataset.bsTheme === "dark" ? "Usar tema claro" : "Usar tema oscuro";
    };

    boton.addEventListener("click", () => {
        const nuevo = raiz.dataset.bsTheme === "dark" ? "light" : "dark";
        raiz.dataset.bsTheme = nuevo;
        try { localStorage.setItem("tema", nuevo); } catch { /* sin almacenamiento: dura hasta recargar */ }
        actualizar();
    });

    actualizar();
})();
