// Iconos como archivos SVG independientes en /iconos/, teñidos con currentColor por máscara CSS.
export function iconoHtml(nombre, clase = '') {
    const limpio = /^[a-z0-9-]+$/.test(nombre || '') ? nombre : 'archivo';
    return '<span class="ico ' + clase + '" aria-hidden="true" style="--ico:url(\'/iconos/' + limpio + '.svg\')"></span>';
}
