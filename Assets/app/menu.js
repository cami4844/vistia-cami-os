// Submenús limpios activados por «⋯»: una sola entrada visible, el resto dentro del menú.
import { iconoHtml } from '/app/iconos.js';

function esc(s) {
    return String(s).replace(/[&<>"']/g, c => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[c]));
}

export function botonMas(id, etiqueta = 'Más acciones') {
    return '<button type="button" class="btn-icono btn-mas" data-menu="' + esc(id) + '" ' +
        'aria-label="' + esc(etiqueta) + '" aria-expanded="false" title="' + esc(etiqueta) + '">' +
        iconoHtml('mas') + '<span class="rotulo">' + esc(etiqueta) + '</span></button>';
}

export function panelMenu(id, items) {
    return '<div class="menu-flotante" data-panel="' + esc(id) + '" hidden>' +
        items.map(it =>
            '<button type="button" class="menu-item' + (it.activo ? ' activo' : '') + '" ' +
            'data-menu-accion="' + esc(it.clave) + '" data-accion="' + esc(it.clave) + '"' +
            (it.titulo ? ' title="' + esc(it.titulo) + '"' : '') + '>' +
            iconoHtml(it.icono || 'archivo') + '<span class="menu-texto">' + esc(it.texto) + '</span>' +
            (it.activo ? iconoHtml('compatibilidad', 'menu-check') : '') +
            '</button>').join('') + '</div>';
}

export function conectarMenus(raiz, alElegir) {
    if (!raiz) return;
    raiz.addEventListener('click', ev => {
        const disparador = ev.target.closest('button[data-menu]');
        if (disparador && raiz.contains(disparador)) {
            const id = disparador.dataset.menu;
            const panel = raiz.querySelector('[data-panel="' + id + '"]');
            if (!panel) return;
            const abierto = panel.hidden;
            raiz.querySelectorAll('.menu-flotante').forEach(p => { p.hidden = true; });
            raiz.querySelectorAll('button[data-menu]').forEach(b => b.setAttribute('aria-expanded', 'false'));
            panel.hidden = !abierto;
            disparador.setAttribute('aria-expanded', abierto ? 'true' : 'false');
            return;
        }
        const item = ev.target.closest('button[data-menu-accion]');
        if (item && raiz.contains(item)) {
            const panel = item.closest('.menu-flotante');
            if (panel) panel.hidden = true;
            raiz.querySelectorAll('button[data-menu]').forEach(b => b.setAttribute('aria-expanded', 'false'));
            alElegir(item.dataset.menuAccion, item);
            return;
        }
        if (!ev.target.closest('.menu-flotante, button[data-menu]')) {
            raiz.querySelectorAll('.menu-flotante').forEach(p => { p.hidden = true; });
            raiz.querySelectorAll('button[data-menu]').forEach(b => b.setAttribute('aria-expanded', 'false'));
        }
    });
}
