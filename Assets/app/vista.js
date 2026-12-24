// Vistia - despachador de visores (todo local, cero internet)
const pantalla = document.getElementById('pantalla');
let estadoActual = null;
let generacionMedia = 0;
let generacionVista = 0;

function origenTexto(estado) {
    return origen(estado);
}

function origenHtml(estado) {
    if (estado.zipi != null) return origen(estado);
    const base = '/html/' + encodeURIComponent(estado.nombre || ('archivo.' + (estado.ext || 'html')));
    return estado.archivoId ? base + '?id=' + encodeURIComponent(estado.archivoId) : base;
}

function esperar(ms) { return new Promise(resolve => setTimeout(resolve, ms)); }

function avisarListo() {
    try { window.chrome?.webview?.postMessage({ cmd: 'listo' }); } catch (e) { }
}

function enviarAlHost(dato) {
    try { window.chrome?.webview?.postMessage(dato); } catch (e) { }
}

// ---------- barra de navegación (historial real, migas y volver) ----------
function aplicarNav(nav) {
    if (!nav) return;
    const atras = document.getElementById('nav-atras');
    const adelante = document.getElementById('nav-adelante');
    const subir = document.getElementById('nav-subir');
    const migas = document.getElementById('migas');
    if (atras) atras.disabled = !nav.puedeAtras;
    if (adelante) adelante.disabled = !nav.puedeAdelante;
    if (subir) subir.disabled = !nav.puedeSubir;
    if (!migas) return;
    const lista = Array.isArray(nav.migas) ? nav.migas : [];
    migas.replaceChildren();
    lista.forEach((m, i) => {
        const esActual = i === lista.length - 1;
        const clicable = !esActual && !!m.ruta;
        const nodo = document.createElement(clicable ? 'button' : 'span');
        nodo.className = 'miga ' + (esActual ? 'miga-actual' : (clicable ? 'miga-btn' : 'miga-punto'));
        nodo.textContent = m.t || '';
        if (clicable) {
            nodo.type = 'button';
            nodo.title = m.t === '…' ? 'Ir a la carpeta superior' : 'Ir a ' + (m.t || 'la carpeta');
            nodo.addEventListener('click', () => enviarAlHost({ cmd: 'nav-ruta', ruta: m.ruta }));
        } else if (esActual) {
            nodo.setAttribute('aria-current', 'page');
            nodo.title = m.t || '';
        }
        migas.appendChild(nodo);
        if (!esActual) {
            const sep = document.createElement('span');
            sep.className = 'miga-sep';
            sep.setAttribute('aria-hidden', 'true');
            sep.textContent = '/';
            migas.appendChild(sep);
        }
    });
    if (migas.scrollWidth > migas.clientWidth) migas.scrollLeft = migas.scrollWidth;
}

function actualizarVolver(estado) {
    const volver = document.getElementById('volver');
    if (!volver) return;
    if (estado.zipVolver) {
        volver.hidden = false;
        volver.textContent = 'Volver a ' + (estado.zipNombre || 'el comprimido');
        volver.title = 'Volver a la lista del comprimido';
        volver.onclick = () => enviarAlHost({ cmd: 'zip-volver' });
    } else if (estado.volverCarpeta) {
        volver.hidden = false;
        volver.textContent = 'Volver a la carpeta';
        volver.title = 'Volver a la carpeta anterior';
        volver.onclick = () => enviarAlHost({ cmd: 'carpeta-volver' });
    } else {
        volver.hidden = true;
        volver.onclick = null;
    }
}

(function conectarBarra() {
    for (const id of ['nav-atras', 'nav-adelante', 'nav-subir']) {
        const boton = document.getElementById(id);
        if (boton) boton.addEventListener('click', () => { if (!boton.disabled) enviarAlHost({ cmd: id }); });
    }
    const enEdicion = () => {
        const a = document.activeElement;
        if (!a) return false;
        const tag = a.tagName.toLowerCase();
        return tag === 'input' || tag === 'textarea' || tag === 'select' || a.isContentEditable;
    };
    const enControlTexto = ev => {
        if (enEdicion()) return true;
        const t = ev.target;
        if (!t || t.nodeType !== 1) return false;
        const tag = t.tagName.toLowerCase();
        return tag === 'input' || tag === 'textarea' || tag === 'select' || !!t.closest('[contenteditable="true"]');
    };
    const enReproductor = () => !!document.querySelector('#pantalla .reproductor');
    const enControlInteractivo = ev => {
        const t = ev.target;
        if (!t || !t.closest) return false;
        return !!t.closest('button, a[href], input, textarea, select, [role="button"], [role="link"], [role="tab"], [contenteditable="true"]');
    };
    const atajoHost = (ev, accion) => {
        ev.preventDefault();
        ev.stopPropagation();
        enviarAlHost({ cmd: 'atajo', accion });
    };
    window.addEventListener('keydown', ev => {
        if (ev.defaultPrevented) return;
        if (ev.key === 'F11' && !ev.ctrlKey && !ev.altKey && !ev.metaKey) { atajoHost(ev, 'pantalla-completa'); return; }
        // Alt+←/→: historial real de vistas.
        if (ev.altKey && !ev.ctrlKey && !ev.metaKey && !ev.shiftKey) {
            if (ev.key === 'ArrowLeft') {
                const b = document.getElementById('nav-atras');
                if (b && !b.disabled) { ev.preventDefault(); enviarAlHost({ cmd: 'nav-atras' }); }
            } else if (ev.key === 'ArrowRight') {
                const b = document.getElementById('nav-adelante');
                if (b && !b.disabled) { ev.preventDefault(); enviarAlHost({ cmd: 'nav-adelante' }); }
            }
            return;
        }
        if (ev.ctrlKey && !ev.altKey && !ev.metaKey && !ev.shiftKey) {
            if (!enEdicion()) {
                const k = ev.key;
                if (k === 'f' || k === 'F') { atajoHost(ev, 'fijar'); return; }
                if (k === 'i' || k === 'I') { atajoHost(ev, 'info'); return; }
                if (k === 'e' || k === 'E') { atajoHost(ev, 'editor'); return; }
                if (k === '+' || k === '=') { atajoHost(ev, 'zoom-mas'); return; }
                if (k === '-' || k === '_') { atajoHost(ev, 'zoom-menos'); return; }
                if (k === '0') { atajoHost(ev, 'zoom-reset'); return; }
            }
            return;
        }
        if (ev.ctrlKey || ev.altKey || ev.metaKey || ev.shiftKey) return;
        // ←/→ archivo: el reproductor conserva sus flechas para buscar y los campos de
        // texto/IME siguen normales. El resto del visor delega en el host.
        if (ev.key === 'ArrowLeft' || ev.key === 'ArrowRight') {
            if (enReproductor() || enControlTexto(ev)) return;
            atajoHost(ev, ev.key === 'ArrowLeft' ? 'anterior' : 'siguiente');
            return;
        }
        // Enter abre con la app del sistema salvo que el foco esté en un control
        // (botones, enlaces, filas del ZIP, campos) que deba recibir la tecla.
        if (ev.key === 'Enter') {
            if (ev.repeat || enControlTexto(ev) || enControlInteractivo(ev)) return;
            atajoHost(ev, 'enter');
        }
    }, true);
    const lateral = ev => {
        // XButton1 = button 3 (atrás), XButton2 = button 4 (adelante).
        if (ev.button === 3) {
            ev.preventDefault();
            const b = document.getElementById('nav-atras');
            if (b && !b.disabled) enviarAlHost({ cmd: 'nav-atras' });
        } else if (ev.button === 4) {
            ev.preventDefault();
            const b = document.getElementById('nav-adelante');
            if (b && !b.disabled) enviarAlHost({ cmd: 'nav-adelante' });
        }
    };
    window.addEventListener('mousedown', lateral, true);
    window.addEventListener('auxclick', lateral, true);
})();

// ruta de contenido: archivo directo o entrada interna del comprimido (sin descomprimir)
function origen(estado) {
    const base = estado.zipi != null
        ? '/zipfile/' + estado.zipi + '/' + encodeURIComponent(estado.ext)
        : '/file/' + encodeURIComponent(estado.ext);
    const id = estado.archivoId || estado.mediaId || '';
    // La identidad evita que WebView2 reutilice /file/mp4 de otro archivo.
    return id ? base + '?id=' + encodeURIComponent(id) : base;
}

function escapar(s) {
    return String(s).replace(/[&<>"']/g, c => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[c]));
}

function tamHumano(b) {
    if (b == null) return '';
    if (b < 1024) return b + ' B';
    if (b < 1048576) return (b / 1024).toFixed(1) + ' KB';
    if (b < 1073741824) return (b / 1048576).toFixed(1) + ' MB';
    return (b / 1073741824).toFixed(2) + ' GB';
}

// ---------- iconos (línea propia, 24×24, trazo uniforme, un solo color) ----------
const ICONOS = {
    imagen: '<rect x="3" y="4" width="18" height="16" rx="3"/><circle cx="8.5" cy="9" r="1.8"/><path d="M3 17l5-5 4 4 3-3 6 6"/>',
    musica: '<path d="M9 18V6l10-2v12"/><circle cx="6.5" cy="18" r="2.5"/><circle cx="16.5" cy="16" r="2.5"/>',
    video: '<rect x="3" y="5" width="18" height="14" rx="3"/><path d="M10 9l5 3-5 3z"/>',
    pdf: '<path d="M6 3h8l4 4v14H6z"/><path d="M14 3v4h4"/><path d="M9.5 16.5c2.2-.4 3.6-1.6 4.5-3.5"/><path d="M9.5 12.5h5"/>',
    documento: '<path d="M6 3h8l4 4v14H6z"/><path d="M14 3v4h4"/><path d="M9 12h6M9 15h6M9 18h4"/>',
    hoja: '<rect x="3.5" y="3.5" width="17" height="17" rx="2.5"/><path d="M3.5 9h17M3.5 15h17M9 3.5v17M15 3.5v17"/>',
    presentacion: '<rect x="3" y="4" width="18" height="13" rx="2.5"/><path d="M12 17v4M8 21h8"/><path d="M10 8l4.5 2.5L10 13z"/>',
    comprimido: '<rect x="6" y="3" width="12" height="18" rx="2"/><path d="M12 3v3M12 8v2.5M12 13v2.5"/><rect x="9.5" y="16" width="5" height="3" rx="1"/>',
    modelo: '<path d="M12 3l8 4.5v9L12 21l-8-4.5v-9z"/><path d="M4 7.5l8 4.5 8-4.5M12 12v9"/>',
    fuente: '<path d="M6 19L11 5h2l5 14"/><path d="M8.5 14h7"/>',
    texto: '<path d="M6 3h8l4 4v14H6z"/><path d="M14 3v4h4"/><path d="M9 13h6M9 17h4"/>',
    carpeta: '<path d="M3.5 6.5a2 2 0 0 1 2-2h4l2.2 2.2h6.8a2 2 0 0 1 2 2V18a2 2 0 0 1-2 2H5.5a2 2 0 0 1-2-2z"/>',
    archivo: '<path d="M6 3h8l4 4v14H6z"/><path d="M14 3v4h4"/><path d="M12 11v6M9.5 14.5L12 17l2.5-2.5"/>'
};
function svgIcono(cat) {
    const d = ICONOS[cat] || ICONOS.archivo;
    return '<svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false">' + d + '</svg>';
}

function categoria(ext) {
    ext = (ext || '').toLowerCase();
    const mapa = {
        png: 'imagen', jpg: 'imagen', jpeg: 'imagen', gif: 'imagen', webp: 'imagen', bmp: 'imagen', svg: 'imagen', ico: 'imagen', tif: 'imagen', tiff: 'imagen', avif: 'imagen', heic: 'imagen', heif: 'imagen', jxl: 'imagen', dng: 'imagen', cr2: 'imagen', cr3: 'imagen', nef: 'imagen', arw: 'imagen', raw: 'imagen', psd: 'imagen', psb: 'imagen', ai: 'imagen', eps: 'imagen', qoi: 'imagen', tga: 'imagen', dds: 'imagen', exr: 'imagen', hdr: 'imagen',
        mp3: 'musica', wav: 'musica', ogg: 'musica', oga: 'musica', flac: 'musica', m4a: 'musica', aac: 'musica', opus: 'musica', wma: 'musica', aiff: 'musica', ape: 'musica',
        mp4: 'video', webm: 'video', mov: 'video', m4v: 'video', mkv: 'video', avi: 'video', wmv: 'video', flv: 'video', mpg: 'video', mpeg: 'video', ts: 'video', m2ts: 'video', '3gp': 'video',
        pdf: 'pdf', docx: 'documento', doc: 'documento', rtf: 'documento', odt: 'documento',
        xlsx: 'hoja', xls: 'hoja', csv: 'hoja', tsv: 'hoja', ods: 'hoja', pptx: 'presentacion', ppt: 'presentacion',
        zip: 'comprimido', rar: 'comprimido', '7z': 'comprimido', jar: 'comprimido', apk: 'comprimido', gz: 'comprimido',
        glb: 'modelo', gltf: 'modelo', obj: 'modelo', stl: 'modelo', ply: 'modelo', fbx: 'modelo', '3ds': 'modelo', dae: 'modelo', '3mf': 'modelo',
        ttf: 'fuente', otf: 'fuente', woff: 'fuente', woff2: 'fuente',
        md: 'texto', txt: 'texto', log: 'texto', json: 'texto', xml: 'texto', html: 'texto', js: 'texto', py: 'texto', cs: 'texto', java: 'texto', css: 'texto'
    };
    return mapa[ext] || 'archivo';
}

// ---------- visores ----------

async function visorImagen(estado, seguir = () => true) {
    if (!seguir()) return;
    pantalla.innerHTML = '<div class="v-imagen"><div class="imagen-herramientas" role="toolbar" aria-label="Transformar imagen">' +
        '<button type="button" data-accion="izquierda" title="Girar 90 grados a la izquierda">Girar −90°</button>' +
        '<button type="button" data-accion="derecha" title="Girar 90 grados a la derecha">Girar +90°</button>' +
        '<button type="button" data-accion="horizontal" aria-pressed="false">Reflejo horizontal</button>' +
        '<button type="button" data-accion="vertical" aria-pressed="false">Reflejo vertical</button>' +
        '<button type="button" data-accion="restablecer" disabled>Restablecer</button></div>' +
        '<div class="imagen-lienzo"><img alt="Vista previa de ' + escapar(estado.nombre || 'imagen') + '"></div></div>';
    const imagen = pantalla.querySelector('img');
    await new Promise((resolve, reject) => {
        imagen.onload = () => resolve();
        imagen.onerror = () => reject(new Error('No se pudo decodificar la imagen con este motor'));
        imagen.src = estado.src || origen(estado);
        if (imagen.complete && imagen.naturalWidth > 0) resolve();
    });
    if (!seguir()) return;
    let giro = 0, horizontal = 1, vertical = 1;
    const restablecer = pantalla.querySelector('[data-accion="restablecer"]');
    function aplicar() {
        imagen.style.transform = 'rotate(' + giro + 'deg) scale(' + horizontal + ',' + vertical + ')';
        restablecer.disabled = giro === 0 && horizontal === 1 && vertical === 1;
        pantalla.querySelector('[data-accion="horizontal"]').setAttribute('aria-pressed', horizontal < 0 ? 'true' : 'false');
        pantalla.querySelector('[data-accion="vertical"]').setAttribute('aria-pressed', vertical < 0 ? 'true' : 'false');
    }
    pantalla.querySelector('.imagen-herramientas').addEventListener('click', ev => {
        const boton = ev.target.closest('button[data-accion]');
        if (!boton) return;
        switch (boton.dataset.accion) {
            case 'izquierda': giro = (giro - 90 + 360) % 360; break;
            case 'derecha': giro = (giro + 90) % 360; break;
            case 'horizontal': horizontal *= -1; break;
            case 'vertical': vertical *= -1; break;
            case 'restablecer': giro = 0; horizontal = vertical = 1; break;
        }
        aplicar();
    });
}

async function visorMedia(estado, seguir = () => true) {
    const { Reproductor } = await import('/app/media/Reproductor.js');
    if (!seguir()) return;
    new Reproductor(estado, pantalla, origen(estado));
}

function visorPdf(estado) {
    pantalla.innerHTML = '<div class="v-pdf"><iframe src="' + origen(estado) + '" title="pdf"></iframe></div>';
}

const LANGS = {
    py: 'python', pyw: 'python', ino: 'cpp', js: 'javascript', mjs: 'javascript', cjs: 'javascript',
    ts: 'typescript', tsx: 'typescript', jsx: 'javascript', cs: 'csharp', java: 'java', kt: 'kotlin',
    c: 'c', h: 'c', cpp: 'cpp', hpp: 'cpp', cc: 'cpp', rs: 'rust', go: 'go', rb: 'ruby', php: 'php',
    sql: 'sql', html: 'xml', htm: 'xml', xml: 'xml', xaml: 'xml', svg: 'xml', css: 'css', scss: 'scss',
    json: 'json', yml: 'yaml', yaml: 'yaml', toml: 'ini', ini: 'ini', cfg: 'ini', conf: 'ini',
    ps1: 'powershell', psm1: 'powershell', bat: 'dos', cmd: 'dos', sh: 'bash', bash: 'bash',
    md: 'markdown', srt: 'plaintext', vtt: 'plaintext', log: 'plaintext', txt: 'plaintext',
    lua: 'lua', pl: 'perl', r: 'r', dart: 'dart', swift: 'swift', scala: 'scala', vb: 'vbnet',
    gradle: 'groovy', diff: 'diff', patch: 'diff', fs: 'fsharp', dart2: 'dart'
};

async function obtenerTexto(estado) {
    const respuesta = await fetch(origenTexto(estado), { headers: { Range: 'bytes=0-4194303' } });
    if (!respuesta.ok) throw new Error('No se pudo leer el texto (HTTP ' + respuesta.status + ')');
    const buf = await respuesta.arrayBuffer();
    let texto;
    try { texto = new TextDecoder('utf-8', { fatal: true }).decode(buf); }
    catch (e) { texto = new TextDecoder('windows-1252').decode(buf); }
    if (texto.charCodeAt(0) === 0xFEFF) texto = texto.slice(1);
    let recortado = false;
    const rango = respuesta.headers.get('Content-Range') || '';
    const m = /bytes\s+0-(\d+)\/(\d+)/i.exec(rango);
    if (m) recortado = Number(m[2]) > Number(m[1]) + 1;
    return { texto, recortado };
}

async function copiarCodigo(texto, boton) {
    try {
        await navigator.clipboard.writeText(texto);
    } catch (e) {
        const area = document.createElement('textarea');
        area.value = texto;
        area.style.position = 'fixed'; area.style.opacity = '0';
        document.body.appendChild(area); area.select();
        document.execCommand('copy'); area.remove();
    }
    boton.textContent = 'Copiado';
    setTimeout(() => { boton.textContent = 'Copiar'; }, 1300);
}

async function visorTexto(estado, destino = pantalla, seguir = () => true) {
    const datos = await obtenerTexto(estado);
    if (!seguir()) return;
    const texto = datos.texto;
    destino.innerHTML = '<div class="v-codigo"><div class="codigo-herramientas"><div class="cod-buscar-caja"><svg class="cod-buscar-ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><circle cx="11" cy="11" r="6.5"/><path d="M16 16l4.5 4.5"/></svg><input type="search" placeholder="Buscar en el código" aria-label="Buscar en el código" autocomplete="off" spellcheck="false"><span class="cod-buscar-linea" aria-hidden="true"></span></div><button type="button" class="cod-buscar">Siguiente</button><span class="cod-conteo" role="status"></span><span class="cod-espacio"></span><button type="button" class="cod-envolver">Ajustar líneas</button><button type="button" class="cod-copiar">Copiar</button><button type="button" class="cod-editor">Abrir en editor</button></div><div class="codigo-aviso"></div><pre><code></code></pre></div>';
    const caja = destino.querySelector('.v-codigo');
    const code = caja.querySelector('code');
    const aviso = caja.querySelector('.codigo-aviso');
    if (datos.recortado) aviso.textContent = 'Vista rápida: se muestran los primeros 4 MB. El archivo original está completo.';
    let lang = LANGS[(estado.ext || '').toLowerCase()] || 'plaintext';
    if (!window.hljs.getLanguage(lang)) lang = 'plaintext';
    const todas = texto.split('\n');
    const limite = 12000;
    if (todas.length > limite) aviso.textContent = 'Vista rápida: se muestran las primeras ' + limite.toLocaleString('es') + ' líneas de ' + todas.length.toLocaleString('es') + '.';
    const visible = todas.length > limite ? todas.slice(0, limite).join('\n') : texto;
    let html;
    try { html = window.hljs.highlight(visible, { language: lang }).value; }
    catch (e) { html = escapar(visible); }
    const partes = html.split('\n');
    let out = '';
    for (let i = 0; i < partes.length; i++) {
        out += '<div class="linea"><span class="num">' + (i + 1) + '</span><span class="cod">' + (partes[i] || ' ') + '</span></div>';
    }
    code.innerHTML = out;
    const lineas = Array.from(code.querySelectorAll('.linea'));
    const busqueda = caja.querySelector('input');
    const conteo = caja.querySelector('.cod-conteo');
    let coincidencias = [];
    let posicion = -1;
    function buscar(avanzar) {
        const q = busqueda.value.toLocaleLowerCase();
        lineas.forEach(l => l.classList.remove('linea-resaltada'));
        if (!q) { coincidencias = []; posicion = -1; conteo.textContent = ''; return; }
        if (!avanzar || !coincidencias.length) {
            coincidencias = lineas.filter(l => l.textContent.toLocaleLowerCase().includes(q));
            posicion = -1;
        }
        conteo.textContent = coincidencias.length ? coincidencias.length + ' coincidencias' : 'Sin coincidencias';
        if (!coincidencias.length) return;
        posicion = (posicion + 1) % coincidencias.length;
        coincidencias[posicion].classList.add('linea-resaltada');
        coincidencias[posicion].scrollIntoView({ block: 'center' });
    }
    busqueda.addEventListener('input', () => buscar(false));
    busqueda.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); buscar(true); } });
    caja.querySelector('.cod-buscar').onclick = () => buscar(true);
    caja.querySelector('.cod-copiar').onclick = ev => copiarCodigo(texto, ev.currentTarget);
    caja.querySelector('.cod-envolver').onclick = ev => {
        caja.classList.toggle('envolver');
        ev.currentTarget.textContent = caja.classList.contains('envolver') ? 'Sin ajuste' : 'Ajustar líneas';
    };
    caja.querySelector('.cod-editor').onclick = () => {
        try { window.chrome?.webview?.postMessage({ cmd: 'abrir-editor' }); } catch (e) { }
    };
}

function crearMarcoHtml(estado) {
    const marco = document.createElement('iframe');
    marco.className = 'html-vivo';
    marco.title = 'Vista renderizada de ' + (estado.nombre || 'página HTML');
    marco.setAttribute('sandbox', '');
    marco.setAttribute('referrerpolicy', 'no-referrer');
    marco.src = origenHtml(estado);
    return marco;
}

function visorHtml(estado) {
    pantalla.innerHTML = '<div class="v-html"><div class="html-aviso">Vista estática aislada: JavaScript, formularios y red desactivados. Abre Código para ver la fuente o Dividir para ver ambas.</div><div class="html-contenido"></div></div>';
    pantalla.querySelector('.html-contenido').appendChild(crearMarcoHtml(estado));
}

async function dividirHtml(estado) {
    pantalla.innerHTML = '<div class="v-html-dividido"><section><div class="html-seccion">Página</div><div class="html-lado"></div></section><section><div class="html-seccion">Código fuente</div><div class="codigo-lado"></div></section></div>';
    pantalla.querySelector('.html-lado').appendChild(crearMarcoHtml(estado));
    await visorTexto(estado, pantalla.querySelector('.codigo-lado'));
}

function limpiarHtmlMarkdown(html) {
    if (window.DOMPurify) {
        return window.DOMPurify.sanitize(html, {
            FORBID_TAGS: ['style', 'form', 'input', 'button', 'textarea', 'select', 'option'],
            FORBID_ATTR: ['style'],
            ALLOW_DATA_ATTR: false
        });
    }
    // Respaldo mínimo si DOMPurify no cargó (no debería ocurrir: es local).
    const plantilla = document.createElement('template');
    plantilla.innerHTML = html;
    plantilla.content.querySelectorAll('script,iframe,object,embed,link,meta,base,form,style').forEach(n => n.remove());
    plantilla.content.querySelectorAll('*').forEach(n => {
        for (const a of Array.from(n.attributes)) {
            if (/^on/i.test(a.name) || (/^(href|src)$/i.test(a.name) && /^\s*javascript:/i.test(a.value))) n.removeAttribute(a.name);
        }
    });
    const caja = document.createElement('div');
    caja.appendChild(plantilla.content.cloneNode(true));
    return caja.innerHTML;
}

async function visorMarkdown(estado, seguir = () => true) {
    const respuesta = await fetch(origen(estado));
    if (!respuesta.ok) throw new Error('No se pudo leer el Markdown (HTTP ' + respuesta.status + ')');
    const texto = await respuesta.text();
    if (!seguir()) return;
    pantalla.innerHTML = '<div class="v-markdown"></div>';
    const caja = pantalla.firstChild;
    const limpio = limpiarHtmlMarkdown(window.marked.parse(texto));
    caja.innerHTML = limpio;
    caja.querySelectorAll('a[href]').forEach(a => {
        const href = a.getAttribute('href') || '';
        if (/^\s*(javascript|data|vbscript):/i.test(href)) a.removeAttribute('href');
    });
    caja.querySelectorAll('img').forEach(i => { i.onerror = () => i.remove(); i.loading = 'lazy'; });
}

async function visorDocx(estado, seguir = () => true) {
    if (!seguir()) return;
    // visor propio: el texto completo sale al instante (parser C#); el formato se pide aparte
    if (estado.textoDocx && estado.textoDocx.length) {
        let parrafos = '';
        for (const p of estado.textoDocx) parrafos += '<p>' + escapar(p) + '</p>';
        pantalla.innerHTML = '<div class="v-docx-texto"><div class="aviso-propio">Texto completo al instante · visor propio de Vistia</div>' +
            '<button class="boton-formato" type="button">Ver con formato</button><div class="docx-parrafos">' + parrafos + '</div></div>';
        pantalla.querySelector('.boton-formato').onclick = () => renderDocxCompleto(estado);
        avisarListo();
        return;
    }
    await renderDocxCompleto(estado, seguir);
}

async function renderDocxCompleto(estado, seguir = () => true) {
    if (!seguir()) return;
    pantalla.innerHTML = '<div class="v-docx"></div>';
    const caja = pantalla.firstChild;
    try {
        const respuesta = await fetch(origen(estado));
        if (!respuesta.ok) throw new Error('No se pudo leer el documento (HTTP ' + respuesta.status + ')');
        const buf = await respuesta.arrayBuffer();
        if (!seguir()) return;
        await window.docx.renderAsync(buf, caja);
    } catch (error) {
        if (seguir()) tarjetaError(estado, error);
    }
}

function letrasColumna(n) {
    // 0 -> A, 1 -> B, ... 26 -> AA
    let s = '';
    n = n + 1;
    while (n > 0) {
        const r = (n - 1) % 26;
        s = String.fromCharCode(65 + r) + s;
        n = Math.floor((n - 1) / 26);
    }
    return s;
}

function tablaHoja(ws) {
    // matriz de celdas con formato visual de la primera fila en negrita
    const todas = window.XLSX.utils.sheet_to_json(ws, { header: 1, raw: false, defval: '' });
    const filas = todas.slice(0, 5000);
    let ancho = 1;
    for (const f of filas) ancho = Math.max(ancho, f.length);
    ancho = Math.min(ancho + 1, 200); // +1 por la columna de números

    let html = '<table class="hoja-tabla"><thead><tr><th class="esquina"></th>';
    for (let c = 1; c < ancho; c++) html += '<th>' + letrasColumna(c - 1) + '</th>';
    html += '</tr></thead><tbody>';
    filas.forEach((fila, i) => {
        html += '<tr><th class="num">' + (i + 1) + '</th>';
        const negrita = i === 0;
        for (let c = 0; c < ancho - 1; c++) {
            const v = fila[c] == null ? '' : String(fila[c]);
            html += '<td' + (negrita && v !== '' ? ' class="fuerte"' : '') + '>' + escapar(v) + '</td>';
        }
        html += '</tr>';
    });
    html += '</tbody></table>';
    if (todas.length > filas.length) html = '<div class="hoja-recorte">Vista rápida: se muestran las primeras 5.000 filas de ' + todas.length.toLocaleString('es') + '.</div>' + html;
    return html;
}

async function visorHoja(estado, seguir = () => true) {
    if (estado.tam > 128 * 1024 * 1024) throw new Error('La hoja supera el límite de 128 MB para lectura en el visor');
    const respuesta = await fetch(origen(estado));
    if (!respuesta.ok) throw new Error('No se pudo leer la hoja (HTTP ' + respuesta.status + ')');
    const buf = await respuesta.arrayBuffer();
    if (!seguir()) return;
    const wb = window.XLSX.read(new Uint8Array(buf), { type: 'array' });
    pantalla.innerHTML = '<div class="v-hoja"><div class="hoja-tabs"></div><div class="hoja-contenido"></div></div>';
    const tabs = pantalla.querySelector('.hoja-tabs');
    const contenido = pantalla.querySelector('.hoja-contenido');
    wb.SheetNames.forEach((nombre, i) => {
        const b = document.createElement('button');
        b.textContent = nombre;
        b.onclick = () => {
            tabs.querySelectorAll('button').forEach(x => x.classList.remove('activa'));
            b.classList.add('activa');
            contenido.innerHTML = tablaHoja(wb.Sheets[nombre]);
        };
        tabs.appendChild(b);
        if (i === 0) b.click();
    });
}

async function visorSqlite(estado, seguir = () => true) {
    pantalla.innerHTML = '<div class="v-sqlite"><div class="sqlite-tabs"></div><div class="sqlite-meta"></div><div class="sqlite-contenido"></div><div class="sqlite-pagina"><button type="button" class="sqlite-prev">Anterior</button><button type="button" class="sqlite-next">Siguiente</button></div></div>';
    const tabs = pantalla.querySelector('.sqlite-tabs');
    const meta = pantalla.querySelector('.sqlite-meta');
    const contenido = pantalla.querySelector('.sqlite-contenido');
    const prev = pantalla.querySelector('.sqlite-prev');
    const next = pantalla.querySelector('.sqlite-next');
    let actual = 0, offset = 0, ticket = 0;
    if (!(estado.tablas || []).length) {
        meta.textContent = 'No hay tablas ni vistas para mostrar';
        prev.hidden = next.hidden = true;
        return;
    }
    async function cargar(indice, inicio) {
        const propio = ++ticket;
        actual = indice;
        offset = Math.max(0, inicio);
        tabs.querySelectorAll('button').forEach((b, i) => b.classList.toggle('activa', i === actual));
        meta.textContent = 'Cargando tabla…';
        contenido.innerHTML = '';
        try {
            const r = await fetch('/sqlite-tabla?id=' + encodeURIComponent(estado.archivoId || '') + '&i=' + actual + '&offset=' + offset, { cache: 'no-store' });
            if (!r.ok) throw new Error(await r.text());
            const datos = await r.json();
            if (!seguir() || propio !== ticket) return;
            let html = '<table class="hoja-tabla"><thead><tr>';
            for (const c of datos.columnas) html += '<th>' + escapar(c) + '</th>';
            html += '</tr></thead><tbody>';
            for (const fila of datos.filas) {
                html += '<tr>';
                for (const valor of fila) html += '<td>' + escapar(valor == null ? '' : String(valor)) + '</td>';
                html += '</tr>';
            }
            contenido.innerHTML = html + '</tbody></table>';
            const desde = datos.total === 0 ? 0 : offset + 1;
            const hasta = Math.min(datos.total, offset + datos.filas.length);
            meta.textContent = datos.nombre + ' · ' + datos.total.toLocaleString('es') + ' filas · ' + desde + '–' + hasta;
            prev.disabled = offset <= 0;
            next.disabled = offset + datos.limite >= datos.total;
        } catch (error) {
            if (propio === ticket && seguir()) meta.textContent = 'No se pudo leer la tabla: ' + (error?.message || error);
        }
    }
    estado.tablas.forEach((tabla, i) => {
        const b = document.createElement('button');
        b.type = 'button';
        b.textContent = tabla.n;
        b.addEventListener('click', () => cargar(i, 0));
        tabs.appendChild(b);
    });
    prev.addEventListener('click', () => cargar(actual, offset - 100));
    next.addEventListener('click', () => cargar(actual, offset + 100));
    await cargar(0, 0);
}

async function visorPptx(estado, seguir = () => true) {
    if (!seguir()) return;
    // visor propio: texto de todas las láminas al instante (parser C#)
    if (estado.laminas && estado.laminas.length) {
        let listado = '';
        for (const l of estado.laminas) {
            listado += '<div class="lamina"><div class="lamina-n">Lámina ' + l.n + '</div><div class="lamina-t">' + escapar(l.t) + '</div></div>';
        }
        pantalla.innerHTML = '<div class="v-pptx-texto"><div class="aviso-propio">Láminas al instante · visor propio de Vistia</div>' +
            '<button class="boton-formato" type="button">Ver las diapositivas</button><div class="laminas">' + listado + '</div></div>';
        pantalla.querySelector('.boton-formato').onclick = () => renderPptxCompleto(estado);
        avisarListo();
        return;
    }
    await renderPptxCompleto(estado, seguir);
}

async function renderPptxCompleto(estado, seguir = () => true) {
    if (!seguir()) return;
    pantalla.innerHTML = '<div class="v-pptx"></div>';
    const caja = pantalla.firstChild;
    try {
        const mod = await import('pptx-preview');
        if (!seguir()) return;
        const respuesta = await fetch(origen(estado));
        if (!respuesta.ok) throw new Error('No se pudo leer la presentación (HTTP ' + respuesta.status + ')');
        const buf = await respuesta.arrayBuffer();
        if (!seguir()) return;
        const visor = mod.init(caja, { width: 940, height: 540 });
        visor.preview(buf);
    } catch (err) {
        if (!seguir()) return;
        pantalla.innerHTML = '<div class="v-tarjeta"><div class="tarjeta">' + svgIcono('presentacion') +
            '<div class="n">Vista de PowerPoint no disponible para este archivo</div>' +
            '<div class="d">Pulsa Enter para abrirlo con PowerPoint</div></div></div>';
    }
}

async function visorPsd(estado, seguir = () => true) {
    try {
        const buf = await (await fetch(origen(estado))).arrayBuffer();
        if (!seguir()) return;
        const lib = window.agPsd || window.agpsd;
        const psd = lib.readPsd(buf);
        if (psd.canvas) {
            pantalla.innerHTML = '<div class="v-psd"><div class="psd-aviso">Vistia · visor propio de Photoshop (.psd)</div></div>';
            const caja = pantalla.querySelector('.v-psd');
            psd.canvas.style.maxWidth = '100%';
            psd.canvas.style.maxHeight = 'calc(100vh - 90px)';
            psd.canvas.style.border = '1px solid var(--linea)';
            psd.canvas.style.background = '#fff';
            caja.appendChild(psd.canvas);
            if (psd.children && psd.children.length) {
                const capas = psd.children.filter(c => c.name).map(c => escapar(c.name)).join(' · ');
                const info = document.createElement('div');
                info.className = 'psd-capas';
                info.textContent = 'Capas: ' + (capas || 'sin nombres');
                caja.appendChild(info);
            }
        } else {
            // sin imagen embebida: lista de capas
            const capas = (psd.children || []).filter(c => c.name);
            let listado = '';
            for (const c of capas) listado += '<div class="lamina"><div class="lamina-n">' + escapar(c.name) + '</div><div class="lamina-t">' + (c.type || 'capa') + '</div></div>';
            if (!listado) listado = '<div class="lamina"><div class="lamina-t">sin capas con nombre</div></div>';
            pantalla.innerHTML = '<div class="v-pptx-texto"><div class="aviso-propio">Este PSD no trae imagen combinada; capas detectadas con el visor propio de Vistia</div>' +
                '<button class="boton-formato">Abrir con tu editor (Enter)</button><div class="laminas">' + listado + '</div></div>';
            pantalla.querySelector('.boton-formato').onclick = () => {
                try { window.chrome?.webview?.postMessage({ cmd: 'abrir' }); } catch (e) { }
            };
        }
        avisarListo();
    } catch (e) {
        tarjetaError(estado, e);
    }
}

async function visorZip(estado, seguir = () => true) {
    if (estado.error) {
        pantalla.innerHTML = '<div class="v-tarjeta"><div class="tarjeta">' + svgIcono('comprimido') +
            '<div class="n">No se pudo abrir el comprimido</div><div class="d">' + escapar(estado.error) + '</div></div></div>';
        return;
    }
    let filas = '';
    for (const f of (estado.filas || [])) {
        const esCarpeta = f.m === 1 || /[\\\/]$/.test(f.n);
        const clicable = !esCarpeta && f.i != null && f.s !== 0 && !f.a;
        const aviso = f.a ? ' <span class="zip-bloqueada">' + escapar(f.a) + '</span>' : '';
        filas += '<tr class="' + (clicable ? 'fila-abrir' : (f.a ? 'fila-bloqueada' : '')) + '"' +
            (clicable ? ' tabindex="0" role="button" aria-label="Abrir ' + escapar(f.n) + '" data-i="' + f.i + '" data-e="' + escapar(f.e) + '" data-n="' + escapar(f.n) + '"' : '') +
            '><td class="' + (esCarpeta ? 'carpeta' : '') + '">' + escapar(f.n) + aviso + '</td><td>' + tamHumano(f.t) + '</td><td>' + tamHumano(f.c) + '</td></tr>';
    }
    pantalla.innerHTML =
        '<div class="v-zip"><div class="zip-cab">' + (estado.totalParcial ? 'Al menos ' : '') + escapar(estado.total) + ' entradas · descomprimido ' + tamHumano(estado.des) +
        ' · comprimido ' + tamHumano(estado.com) +
        (estado.omitidas > 0 ? ' · se muestran las primeras ' + escapar(estado.filas.length) : '') +
        (estado.inseguras > 0 ? ' · ' + escapar(estado.inseguras) + ' rutas bloqueadas' : '') +
        ' · lectura directa máxima 64 MB, sin extracción a disco</div>' +
        '<div class="zip-lista"><table><thead><tr><th>Entrada</th><th>Tamaño</th><th>Comprimido</th></tr></thead><tbody>' + filas + '</tbody></table></div></div>';
    if (estado.mc) {
        try {
            const modulo = await import('/app/minecraft.js');
            if (!seguir()) return;
            const lista = pantalla.querySelector('.zip-lista');
            const panel = modulo.crearMinecraftPanel(estado, lista);
            if (panel) pantalla.querySelector('.v-zip').insertBefore(panel, lista);
        } catch (e) {
            // El panel Minecraft es un extra: si falla, la lista del ZIP sigue usable.
            enviarAlHost({ cmd: 'jserror', msg: 'Minecraft: ' + String((e && e.message) || e) });
        }
    }
    // abrir entradas internas sin descomprimir (ratón y teclado)
    const abrirFila = tr => {
        enviarAlHost({
            cmd: 'zip-abrir', i: parseInt(tr.dataset.i, 10),
            ext: tr.dataset.e || '', nombre: tr.dataset.n || ''
        });
    };
    pantalla.querySelectorAll('tr.fila-abrir').forEach(tr => {
        tr.onclick = () => abrirFila(tr);
        tr.onkeydown = ev => {
            if (ev.key === 'Enter' || ev.key === ' ') { ev.preventDefault(); abrirFila(tr); }
        };
    });
}

function visorCarpeta(estado) {
    let items = '';
    for (const it of (estado.items || [])) {
        const mini = it.t
            ? '<img src="' + it.t + '" alt="" loading="lazy">'
            : svgIcono(it.cat);
        const nombre = escapar(it.n || '');
        items += '<button type="button" class="item-car" data-n="' + nombre + '" title="' + nombre + '" aria-label="Abrir ' + nombre + '">' +
            '<div class="mini">' + mini + '</div><div class="nom">' + nombre + '</div></button>';
    }
    pantalla.innerHTML = '<div class="v-carpeta">' + (items || '<div class="aviso-carga">Carpeta vacía</div>') + '</div>';
    pantalla.querySelectorAll('button.item-car').forEach(boton => {
        boton.addEventListener('click', () => {
            try { window.chrome?.webview?.postMessage({ cmd: 'carpeta-abrir', nombre: boton.dataset.n || '' }); } catch (e) { }
        });
    });
}

async function visorFuente(estado, seguir = () => true) {
    const familia = 'VistiaVistaFuente';
    pantalla.innerHTML = '<div class="v-fuente">' +
        '<div class="fuente-etiqueta">Vista previa de la fuente · ' + escapar((estado.ext || '').toLowerCase()) + '</div>' +
        '<div class="muestra1">AaBbCcDdEeFf 0123456789</div>' +
        '<div class="muestra1 fuente-acento">áéíóú ÁÉÍÓÚ ñÑ üÜ ¿? ¡!</div>' +
        '<hr><div class="muestra2">El trazo se ve nítido en Vistia.</div>' +
        '<div class="muestra2 fuente-cursiva">Vista previa de la fuente ' + escapar(estado.nombre || '') + '</div>' +
        '<hr><div class="muestra3">ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz 0123456789 !@#%*()[]{} - _ = + / &amp;</div>' +
        '</div>';
    const caja = pantalla.firstChild;
    // FontFace + CSSOM: no hace falta <style> ni style="" (CSP estricta para estilos).
    try {
        const fuente = new FontFace(familia, 'url("' + origen(estado) + '")');
        await fuente.load();
        if (!seguir()) return;
        document.fonts.add(fuente);
        caja.style.fontFamily = '"' + familia + '", "Segoe UI Variable Text", "Segoe UI", sans-serif';
    } catch (e) {
        // La vista sigue legible con la tipografía de respaldo.
    }
}

function visorTarjeta(estado) {
    const cat = estado.cat || categoria(estado.ext);
    if (estado.error) {
        pantalla.innerHTML = '<div class="v-tarjeta"><div class="tarjeta">' + svgIcono(cat) +
            '<div class="n">No se pudo mostrar ' + escapar(estado.nombre || 'el archivo') + '</div>' +
            '<div class="d">' + escapar(estado.error) + '</div><div class="pista">Pulsa Enter para abrirlo con su aplicación</div></div></div>';
        return;
    }
    pantalla.innerHTML = '<div class="v-tarjeta"><div class="tarjeta">' + svgIcono(cat) +
        '<div class="n">' + escapar(estado.nombre) + '</div>' +
        '<div class="d">' + (estado.ext ? escapar(estado.ext.toUpperCase()) + ' · ' : '') + tamHumano(estado.tam) +
        (estado.modif ? ' · modificado ' + escapar(estado.modif) : '') + '</div>' +
        '<div class="pista">Enter abre con su aplicación · Espacio cierra</div></div></div>';
}

function tarjetaError(estado, err) {
    pantalla.innerHTML = '<div class="v-tarjeta"><div class="tarjeta">' + svgIcono('archivo') +
        '<div class="n">No se pudo mostrar</div>' +
        '<div class="d">' + escapar(err && err.message || err) + '</div>' +
        '<div class="pista">Pulsa Enter para abrirlo con su aplicación</div></div></div>';
}

// ---------- mensajes del host ----------
function detenerVisores() {
    generacionVista++;
    generacionMedia++;
    try { if (window.__pararMedia) window.__pararMedia(); }
    catch (e) { try { window.chrome?.webview?.postMessage({ cmd: 'jserror', msg: 'stop media: ' + String(e) }); } catch (_) { } }
    try { if (window.__parar3d) window.__parar3d(); }
    catch (e) { try { window.chrome?.webview?.postMessage({ cmd: 'jserror', msg: 'stop 3d: ' + String(e) }); } catch (_) { } }
    window.__alternarMedia = null;
    window.__pararMedia = null;
    window.__mediaTecla = null;
    window.__parar3d = null;
}

function ejecutarVista(accion, estado) {
    Promise.resolve(accion()).then(() => {
        // Una promesa anterior no puede ocultar la carga del archivo nuevo.
        if (estado && estado === estadoActual) avisarListo();
    }).catch(e => {
        if (estado && estado !== estadoActual) return;
        tarjetaError(estado || estadoActual || { modo: '?' }, e);
        avisarListo();
        try { window.chrome?.webview?.postMessage({ cmd: 'jserror', msg: String(e && e.message || e) }); } catch (_) { }
    });
}

try {
    window.chrome?.webview?.addEventListener('message', ev => {
        const d = ev.data || {};
        if (d.cmd === 'toggle' && window.__alternarMedia) window.__alternarMedia();
        if (d.cmd === 'media-tecla' && d.tecla && window.__mediaTecla) window.__mediaTecla(String(d.tecla));
        if (d.cmd === 'stop') detenerVisores();
        if (d.cmd === 'estado' && d.estado) {
            try { window.chrome?.webview?.postMessage({ cmd: 'estado-recibido', modo: d.estado.modo }); } catch (e) { }
            detenerVisores();
            estadoActual = d.estado;
            pantalla.innerHTML = '';
            ejecutarVista(() => mostrarEstado(estadoActual), estadoActual);
            return;
        }
        if (d.cmd === 'nav' && d.nav) {
            aplicarNav(d.nav);
            if (estadoActual) estadoActual.nav = d.nav;
            return;
        }
        if (d.cmd === 'imagen-transform' && d.accion) {
            const permitidas = ['izquierda', 'derecha', 'horizontal', 'vertical', 'restablecer'];
            if (!permitidas.includes(d.accion)) return;
            const boton = pantalla.querySelector('[data-accion="' + d.accion + '"]');
            if (boton && !boton.disabled) boton.click();
            return;
        }
        if (!estadoActual) return;
        if (d.cmd === 'codigo' && (estadoActual.modo === 'html' || estadoActual.modo === 'markdown')) {
            detenerVisores();
            ejecutarVista(() => visorTexto(estadoActual), estadoActual);
        }
        if (d.cmd === 'pagina') {
            detenerVisores();
            if (estadoActual.modo === 'html') ejecutarVista(() => visorHtml(estadoActual), estadoActual);
            else if (estadoActual.modo === 'markdown') ejecutarVista(() => visorMarkdown(estadoActual), estadoActual);
            else ejecutarVista(() => mostrarEstado(estadoActual), estadoActual);
        }
        if (d.cmd === 'dividir' && estadoActual.modo === 'html') {
            detenerVisores();
            ejecutarVista(() => dividirHtml(estadoActual), estadoActual);
        }
    });
} catch (e) { }

// ---------- visores ----------
function actualizarCompatibilidad(estado) {
    const insignia = document.getElementById('compatibilidad');
    if (!insignia) return;
    if (!estado.nivelTexto) { insignia.hidden = true; return; }
    insignia.hidden = false;
    insignia.className = 'nivel-' + (estado.nivel || 'metadatos');
    insignia.textContent = estado.nivelTexto + (estado.formatoDetectado ? ' · ' + estado.formatoDetectado : '');
    insignia.title = (estado.deteccion || '') + (estado.avisoCompatibilidad ? '\n' + estado.avisoCompatibilidad : '');
}

async function mostrarEstado(estado) {
    const generacion = ++generacionVista;
    const seguir = () => generacion === generacionVista;
    document.body.className = estado.tema === 'oscuro' ? 'tema-oscuro' : 'tema-claro';
    actualizarCompatibilidad(estado);
    aplicarNav(estado.nav);
    actualizarVolver(estado);
    switch (estado.modo) {
        case 'imagenweb': await visorImagen(estado, seguir); break;
        case 'media': await visorMedia(estado, seguir); break;
        case 'skin': { const m = await import('/app/skin.js'); if (!seguir()) return; await m.initSkin(estado, pantalla, seguir); break; }
        case 'pdf': if (seguir()) visorPdf(estado); break;
        case 'html': if (seguir()) visorHtml(estado); break;
        case 'texto': await visorTexto(estado, pantalla, seguir); break;
        case 'markdown': await visorMarkdown(estado, seguir); break;
        case 'docx': await visorDocx(estado, seguir); break;
        case 'hoja': await visorHoja(estado, seguir); break;
        case 'sqlite': await visorSqlite(estado, seguir); break;
        case 'presentacion': await visorPptx(estado, seguir); break;
        case 'zip': await visorZip(estado, seguir); break;
        case 'carpeta': if (seguir()) visorCarpeta(estado); break;
        case 'fuente': await visorFuente(estado, seguir); break;
        case 'modelo3d': { const m = await import('/app/modelo.js'); if (!seguir()) return; await m.initModelo(estado, pantalla, seguir); break; }
        case 'psd': await visorPsd(estado, seguir); break;
        default: if (seguir()) visorTarjeta(estado); break;
    }
}

// Puente mínimo para automatización y verificación del visor dentro de Vistia.
window.__vistia = Object.freeze({
    codigo: () => visorTexto(estadoActual),
    dividir: () => dividirHtml(estadoActual),
    pagina: () => visorHtml(estadoActual),
    estado: () => estadoActual
});

// ---------- principal ----------
async function obtenerEstadoInicial() {
    // 202 significa que C# aún prepara el estado: esperar SIN bloquear WebView2.
    for (let intento = 0; intento < 1200; intento++) {
        const respuesta = await fetch('/estado.json', { cache: 'no-store' });
        if (respuesta.status === 202) { await esperar(50); continue; }
        if (!respuesta.ok) throw new Error('No se pudo obtener el archivo (HTTP ' + respuesta.status + ')');
        return await respuesta.json();
    }
    throw new Error('La preparación tardó demasiado; vuelve a abrir la vista');
}

(async () => {
    try {
        const estado = await obtenerEstadoInicial();
        // Si el host envió un estado nuevo durante la espera, ese mensaje manda.
        if (estadoActual === null) {
            estadoActual = estado;
            await mostrarEstado(estado);
        }
    } catch (err) {
        tarjetaError({ modo: '?' }, err);
    }
    avisarListo();
})();
