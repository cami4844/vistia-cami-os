// Vistia · puente clásico cargado antes del módulo principal.
// Vive en archivo propio para que la CSP no necesite 'unsafe-inline'.
(function () {
    'use strict';

    function enviar(dato) {
        try { window.chrome && window.chrome.webview && window.chrome.webview.postMessage(dato); } catch (e) { }
    }

    window.addEventListener('error', function (e) {
        enviar({ cmd: 'jserror', msg: String((e && e.message) || e) });
    });
    window.addEventListener('unhandledrejection', function (e) {
        enviar({ cmd: 'jserror', msg: String((e && e.reason) || e) });
    });

    // Enlaces externos: se abren en el navegador del sistema; los locales no navegan.
    document.addEventListener('click', function (ev) {
        const enlace = ev.target && ev.target.closest ? ev.target.closest('a[href]') : null;
        if (!enlace) return;
        if (enlace.closest('.barra-vistia')) return;
        ev.preventDefault();
        let destino;
        try { destino = new URL(enlace.getAttribute('href'), location.href); } catch (e) { return; }
        if (destino.protocol !== 'http:' && destino.protocol !== 'https:') return;
        if (destino.origin === location.origin || destino.hostname === 'vistia.local') return;
        enviar({ cmd: 'abrir-enlace', url: destino.href });
    });

    // Informa al host si el foco está en un control interactivo o de texto:
    // así Espacio/Escape siguen funcionando sin robar teclas al contenido.
    function informarFocoInteractivo() {
        const a = document.activeElement;
        let interactivo = false;
        let texto = false;
        if (a) {
            const tag = a.tagName.toLowerCase();
            const rol = (a.getAttribute('role') || '').toLowerCase();
            interactivo = ['input', 'textarea', 'select', 'button', 'a', 'iframe'].includes(tag) ||
                a.isContentEditable || ['textbox', 'searchbox', 'combobox', 'button', 'link', 'slider', 'tab'].includes(rol);
            texto = ['input', 'textarea', 'select', 'iframe'].includes(tag) || a.isContentEditable ||
                ['textbox', 'searchbox', 'combobox'].includes(rol);
        }
        enviar({ cmd: 'foco-interactivo', valor: interactivo, texto });
    }
    document.addEventListener('focusin', informarFocoInteractivo);
    document.addEventListener('focusout', function () { setTimeout(informarFocoInteractivo, 0); });
    document.addEventListener('pointerdown', informarFocoInteractivo);
    document.addEventListener('keydown', informarFocoInteractivo);
    window.addEventListener('load', informarFocoInteractivo);
    informarFocoInteractivo();
})();
