// Vistia - despachador de visores (todo local, cero internet)
import { iconoHtml } from '/app/iconos.js';
import { botonMas, panelMenu, conectarMenus } from '/app/menu.js';
const pantalla = document.getElementById('pantalla');
let estadoActual = null;
let generacionMedia = 0;
let generacionVista = 0;
let vistaMarco = null;      // { pestana, editable, original, directo, estado }
let edicion = null;         // { base, eol, activo, bloqueada, guardando }
let estadoPendiente = null; // estado recibido mientras hay cambios sin guardar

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

window.addEventListener('beforeunload', ev => {
    if (hayCambiosSinGuardar()) { ev.preventDefault(); ev.returnValue = ''; }
});

// ---------- pestañas «Vista previa» / «Original» y edición ----------
function cuerpoVista() {
    return document.querySelector('#pantalla .vista-cuerpo') || pantalla;
}

function modosConOriginal(estado) {
    if (!estado || estado.error) return false;
    // En 3D la vista por defecto ES el modelo; el código/datos originales van en el submenú ⋯.
    return ['imagenweb', 'skin', 'hoja', 'markdown', 'psd', 'tarjeta'].includes(estado.modo);
}

function puedeEditar(estado) {
    return !!(estado && estado.editable && estado.zipi == null &&
        estado.editableDirecto !== false && !estado.error);
}

function puedeExtraerCopia(estado) {
    return !!(estado && estado.zipi != null && estado.editable && !estado.error);
}

function hayCambiosSinGuardar() {
    return !!(edicion && edicion.activo && !edicion.bloqueada && edicion.area &&
        edicion.area.value !== edicion.base);
}

function toast(texto) {
    const nodo = document.createElement('div');
    nodo.className = 'vista-toast';
    nodo.setAttribute('role', 'status');
    nodo.textContent = texto;
    document.body.appendChild(nodo);
    setTimeout(() => nodo.remove(), 4200);
}

function modalOpciones(titulo, mensaje, opciones) {
    return new Promise(resolve => {
        const capa = document.createElement('div');
        capa.className = 'vista-modal';
        capa.setAttribute('role', 'dialog');
        capa.setAttribute('aria-modal', 'true');
        capa.innerHTML = '<div class="vista-modal-caja"><h3></h3><p></p><div class="vista-modal-acciones"></div></div>';
        capa.querySelector('h3').textContent = titulo;
        capa.querySelector('p').textContent = mensaje;
        const fila = capa.querySelector('.vista-modal-acciones');
        let cerrada = false;
        const elegir = valor => {
            if (cerrada) return;
            cerrada = true;
            capa.remove();
            resolve(valor);
        };
        for (const op of opciones) {
            const boton = document.createElement('button');
            boton.type = 'button';
            boton.textContent = op.texto;
            if (op.primario) boton.className = 'primario';
            boton.addEventListener('click', () => elegir(op.valor));
            fila.appendChild(boton);
        }
        document.body.appendChild(capa);
        const primero = fila.querySelector('button');
        if (primero) primero.focus();
    });
}

let observadorBarra = null;

function botonConIcono(tipo, valor, icono, texto, primario = false, titulo = '') {
    return '<button type="button" class="' + (primario ? 'primario ' : '') + 'btn-icono" ' +
        (tipo === 'pestana' ? 'data-pestana="' + valor + '" role="tab"' : 'data-accion="' + valor + '"') +
        (titulo ? ' title="' + escapar(titulo) + '" aria-label="' + escapar(titulo) + '"' : '') + '>' +
        iconoHtml(icono) + '<span class="rotulo">' + escapar(texto) + '</span></button>';
}

function actualizarCompactacion() {
    if (!vistaMarco || !vistaMarco.marco) return;
    const barra = vistaMarco.marco.querySelector('.vista-barra');
    if (!barra) return;
    const ancho = barra.clientWidth;
    vistaMarco.marco.classList.toggle('barra-compacta', ancho <= 740);
    vistaMarco.marco.classList.toggle('barra-micro', ancho <= 470);
}

function modalInfo(estado) {
    if (!estado) return;
    const filas = [];
    const añadir = (clave, valor) => {
        if (valor == null || valor === '') return;
        filas.push('<div class="info-fila"><strong>' + escapar(clave) + '</strong><span>' + escapar(String(valor)) + '</span></div>');
    };
    añadir('Archivo', estado.nombre);
    añadir('Extensión', estado.ext ? '.' + estado.ext : 'sin extensión');
    if (estado.modo === 'carpeta') añadir('Contenido', (estado.items ? estado.items.length : 0) + ' elementos');
    else añadir('Tamaño', tamHumano(estado.tam));
    añadir('Modificado', estado.modif);
    añadir('Vista', estado.modo);
    añadir('Formato detectado', estado.formatoDetectado);
    añadir('Detección', estado.deteccion);
    añadir('Compatibilidad', estado.nivelTexto);
    añadir('Aviso', estado.avisoCompatibilidad);
    añadir('Dimensiones', estado.ancho && estado.alto ? estado.ancho + ' × ' + estado.alto + ' px' : '');
    añadir('Fotogramas', estado.fotogramas > 1 ? estado.fotogramas : '');
    añadir('Formato original', estado.formatoOriginal);
    añadir('Edición', estado.editable ? (estado.zipi != null ? 'copia extraíble del comprimido' : 'permitida hasta 4 MB') : 'solo lectura');
    if (estado.edicionAviso) añadir('Aviso de edición', estado.edicionAviso);
    if (estado.zipNombre) añadir('Comprimido', estado.zipNombre + (estado.zipi != null ? ' · entrada #' + estado.zipi : ''));
    if (estado.total != null) añadir('Entradas', estado.total + (estado.totalParcial ? ' (parcial)' : ''));
    if (estado.des != null) añadir('Descomprimido', tamHumano(estado.des));
    if (estado.com != null) añadir('Comprimido', tamHumano(estado.com));
    if (estado.inseguras > 0) añadir('Rutas bloqueadas', estado.inseguras);
    if (estado.tablas) añadir('Tablas SQLite', estado.tablas.length);
    const m3 = estado.meta3d;
    if (m3) {
        añadir('Formato 3D', m3.formato);
        añadir('Triángulos', m3.triangulos != null ? m3.triangulos.toLocaleString('es') : '');
        añadir('Capas', m3.capas != null ? m3.capas : '');
        añadir('Segmentos', m3.segmentos != null ? m3.segmentos.toLocaleString('es') : '');
        añadir('Filamento estimado', m3.filamentoMm != null ? m3.filamentoMm + ' mm' : '');
        if (m3.tiempoSeg != null) {
            const h = Math.floor(m3.tiempoSeg / 3600), min = Math.floor((m3.tiempoSeg % 3600) / 60), s = m3.tiempoSeg % 60;
            añadir('Tiempo estimado', (h ? h + ' h ' : '') + (h || min ? min + ' min ' : '') + s + ' s');
        }
        añadir('Encabezado', m3.encabezado);
        añadir('Unidades', m3.unidades);
        if (m3.min && m3.max) añadir('Límites (bbox)', 'min ' + m3.min.join(', ') + ' · max ' + m3.max.join(', '));
    }
    const mc = estado.mc;
    if (mc) {
        añadir('Paquete Minecraft', mc.name || mc.worldName || estado.nombre);
        añadir('Descripción', mc.description || mc.kind);
        añadir('Versión', mc.version || mc.minEngineVersion);
        añadir('Cargador', mc.loader || mc.modId);
        if (mc.warnings && mc.warnings.length) añadir('Avisos MC', mc.warnings.join(' · '));
    }
    const capa = document.createElement('div');
    capa.className = 'vista-modal';
    capa.setAttribute('role', 'dialog');
    capa.setAttribute('aria-modal', 'true');
    capa.innerHTML = '<div class="vista-modal-caja vista-info">' +
        '<h3>' + iconoHtml('info') + ' Información del archivo</h3>' +
        '<div class="info-lista">' + filas.join('') + '</div>' +
        '<div class="vista-modal-acciones"></div></div>';
    const fila = capa.querySelector('.vista-modal-acciones');
    if (!estado.zipi) {
        const abrir = document.createElement('button');
        abrir.type = 'button';
        abrir.textContent = 'Abrir con la app del sistema';
        abrir.addEventListener('click', () => { cerrarInfo(); enviarAlHost({ cmd: 'abrir' }); });
        fila.appendChild(abrir);
    }
    const cerrar = document.createElement('button');
    cerrar.type = 'button';
    cerrar.className = 'primario';
    cerrar.textContent = 'Cerrar';
    cerrar.addEventListener('click', cerrarInfo);
    fila.appendChild(cerrar);
    function cerrarInfo() { capa.remove(); }
    capa.addEventListener('click', ev => { if (ev.target === capa) cerrarInfo(); });
    document.body.appendChild(capa);
    cerrar.focus();
}

function sincronizarBarra() {
    if (!vistaMarco || !vistaMarco.marco) return;
    const pestanaActiva = edicion && edicion.activo ? null : vistaMarco.pestana;
    const etiquetaEditar = edicion && edicion.activo ? 'Salir de edición' : 'Editar';
    vistaMarco.marco.querySelectorAll('[data-pestana]').forEach(b => {
        b.classList.toggle('activa', b.dataset.pestana === pestanaActiva);
        b.disabled = !!(edicion && edicion.activo && !hayCambiosSinGuardar());
    });
    vistaMarco.marco.querySelectorAll('[data-accion="editar"] .rotulo').forEach(r => { r.textContent = etiquetaEditar; });
    const media = window.__mediaMenu ? window.__mediaMenu() : null;
    vistaMarco.marco.querySelectorAll('[data-panel="vista"] .menu-item').forEach(b => {
        const clave = b.dataset.menuAccion;
        const txt = b.querySelector('.menu-texto');
        if (clave === 'editar' && txt) txt.textContent = etiquetaEditar;
        if (clave === 'previo' || clave === 'original') b.classList.toggle('activo', clave === pestanaActiva);
        if (clave === 'original3d' && txt)
            txt.textContent = (vistaMarco.pestana === 'original' || pestanaActiva === 'original')
                ? 'Volver al modelo 3D' : 'Ver código y datos originales';
        if (clave === 'media-bucle' && txt) {
            txt.textContent = media && media.bucle ? 'Bucle: activado' : 'Bucle: desactivado';
            b.classList.toggle('activo', !!(media && media.bucle));
        }
        if (clave === 'media-velocidad' && txt) txt.textContent = 'Velocidad: ' + (media ? media.velocidad + '×' : '1×');
        if (clave === 'fijar' && txt) txt.textContent = media && media.fijado ? 'Desfijar vista' : 'Fijar vista';
        if (clave === 'docx-texto') b.classList.toggle('activo', !!estadoActual?.__docxTexto);
        if (clave === 'docx-formato') b.classList.toggle('activo', !estadoActual?.__docxTexto);
    });
}

function ejecutarAccionBarra(valor) {
    if (!vistaMarco || !estadoActual) return;
    switch (valor) {
        case 'previo':
        case 'original':
            if (valor === vistaMarco.pestana) return;
            if (edicion && edicion.activo) { confirmarSalidaEdicion(() => cambiarPestana(valor)); return; }
            cambiarPestana(valor);
            break;
        case 'original3d':
            if (vistaMarco.pestana === 'original') {
                vistaMarco.pestana = 'previo';
                sincronizarBarra();
                ejecutarVista(() => mostrarEstado(estadoActual, true), estadoActual);
            } else {
                if (edicion && edicion.activo) { confirmarSalidaEdicion(() => cambiarPestana('original')); return; }
                vistaMarco.pestana = 'original';
                sincronizarBarra();
                ejecutarVista(() => renderOriginal(estadoActual), estadoActual);
            }
            break;
        case 'editar':
            if (edicion && edicion.activo) confirmarSalidaEdicion(() => salirDeEdicion());
            else abrirEdicion(estadoActual);
            break;
        case 'extraer': extraerCopiaZip(estadoActual); break;
        case 'info': modalInfo(estadoActual); break;
        case 'abrir': enviarAlHost({ cmd: 'abrir' }); break;
        case 'fijar': enviarAlHost({ cmd: 'atajo', accion: 'fijar' }); break;
        case 'media-bucle': if (window.__mediaMenu) window.__mediaMenu('bucle'); sincronizarBarra(); break;
        case 'media-velocidad': if (window.__mediaMenu) window.__mediaMenu('velocidad'); sincronizarBarra(); break;
        case 'media-pip': if (window.__mediaMenu) window.__mediaMenu('pip'); break;
        case 'media-pantalla': if (window.__mediaMenu) window.__mediaMenu('pantalla'); break;
        case 'docx-formato': estadoActual.__docxTexto = false; sincronizarBarra(); ejecutarVista(() => visorDocx(estadoActual), estadoActual); break;
        case 'docx-texto': estadoActual.__docxTexto = true; sincronizarBarra(); ejecutarVista(() => visorDocx(estadoActual), estadoActual); break;
    }
}

function prepararMarco(estado) {
    if (observadorBarra) { observadorBarra.disconnect(); observadorBarra = null; }
    const conOriginal = modosConOriginal(estado);
    const conEditar = puedeEditar(estado);
    const conExtraer = puedeExtraerCopia(estado);
    const marco = document.createElement('div');
    marco.className = 'vista-marco';
    const tabs = conOriginal
        ? '<div class="vista-tabs" role="tablist" aria-label="Vistas del archivo">' +
          botonConIcono('pestana', 'previo', 'vista-previa', 'Vista previa', false, 'Vista previa') +
          botonConIcono('pestana', 'original', 'original', 'Original', false, 'Ver archivo original') +
          '</div>'
        : '';
    const acciones = (conEditar
        ? botonConIcono('accion', 'editar', 'editar', 'Editar', true, 'Editar este archivo') : '') +
        botonMas('vista', 'Más acciones');
    const items = [];
    if (conOriginal) {
        items.push({ clave: 'previo', icono: 'vista-previa', texto: 'Vista previa', activo: true });
        items.push({ clave: 'original', icono: 'original', texto: 'Original', activo: false });
    }
    if (estado.modo === 'modelo3d')
        items.push({ clave: 'original3d', icono: 'original', texto: 'Ver código y datos originales' });
    if (conEditar) items.push({ clave: 'editar', icono: 'editar', texto: 'Editar', activo: false });
    if (conExtraer) items.push({ clave: 'extraer', icono: 'extraer', texto: 'Extraer copia para editar' });
    if (estado.modo === 'docx') {
        items.push({ clave: 'docx-formato', icono: 'vista-previa', texto: 'Vista con formato', activo: true });
        items.push({ clave: 'docx-texto', icono: 'texto', texto: 'Texto rápido' });
    }
    if (estado.modo === 'media') {
        items.push({ clave: 'media-bucle', icono: 'girar', texto: 'Bucle: desactivado' });
        items.push({ clave: 'media-velocidad', icono: 'modelo', texto: 'Velocidad: 1×' });
        items.push({ clave: 'media-pip', icono: 'vista-previa', texto: 'Imagen en imagen (PiP)' });
        items.push({ clave: 'media-pantalla', icono: 'original', texto: 'Pantalla completa' });
        items.push({ clave: 'fijar', icono: 'compatibilidad', texto: 'Fijar vista' });
    }
    items.push({ clave: 'info', icono: 'info', texto: 'Información del archivo' });
    if (!estado.zipi) items.push({ clave: 'abrir', icono: 'editor-externo', texto: 'Abrir con la app del sistema' });
    marco.innerHTML = '<div class="vista-barra">' + tabs +
        '<div class="vista-acciones">' + acciones + '</div>' +
        panelMenu('vista', items) +
        (estado.edicionAviso ? '<span class="vista-aviso-accion">' + escapar(estado.edicionAviso) + '</span>' : '') +
        '</div><div class="vista-cuerpo"></div>';
    pantalla.replaceChildren(marco);
    vistaMarco = { pestana: 'previo', editable: conEditar || conExtraer, original: conOriginal,
        directo: conEditar, estado, marco };
    conectarMenus(marco, ejecutarAccionBarra);
    marco.querySelectorAll('.vista-tabs button[data-pestana], .vista-acciones button[data-accion="editar"]').forEach(boton => {
        boton.addEventListener('click', () => {
            if (boton.dataset.pestana) ejecutarAccionBarra(boton.dataset.pestana);
            else ejecutarAccionBarra('editar');
        });
    });
    sincronizarBarra();
    actualizarCompactacion();
    if (window.ResizeObserver) {
        observadorBarra = new ResizeObserver(actualizarCompactacion);
        observadorBarra.observe(marco.querySelector('.vista-barra'));
    }
}

function cambiarPestana(nombre) {
    if (!vistaMarco || !estadoActual) return;
    detenerVisores();
    vistaMarco.pestana = nombre;
    sincronizarBarra();
    ejecutarVista(() => nombre === 'original' ? renderOriginal(estadoActual)
        : mostrarEstado(estadoActual, true), estadoActual);
}

function confirmarSalidaEdicion(despues) {
    if (!hayCambiosSinGuardar()) { edicion = null; despues(); return; }
    const nombre = estadoActual?.nombre || 'este archivo';
    modalOpciones('Cambios sin guardar', 'Tienes cambios sin guardar en ' + nombre + '. ¿Qué quieres hacer?', [
        { valor: 'guardar', texto: 'Guardar cambios', primario: true },
        { valor: 'descartar', texto: 'Descartar cambios' },
        { valor: 'cancelar', texto: 'Cancelar' }
    ]).then(async opcion => {
        if (opcion === 'cancelar') return;
        if (opcion === 'descartar') { edicion = null; despues(); return; }
        if (await guardarEdicion(false)) { edicion = null; despues(); }
    });
}

function salirDeEdicion() {
    if (!vistaMarco) return;
    edicion = null;
    vistaMarco.pestana = 'previo';
    sincronizarBarra();
    ejecutarVista(() => mostrarEstado(estadoActual, true), estadoActual);
}

function normalizarEOL(texto, eol) {
    return eol === '\r\n' ? texto.replace(/\r\n|\r|\n/g, '\r\n') : texto.replace(/\r\n|\r/g, '\n');
}

async function guardarEdicion(confirma = true) {
    if (!edicion || !edicion.activo) return false;
    if (edicion.bloqueada) { toast('El archivo cambió; no se puede guardar esta edición.'); return false; }
    if (edicion.guardando) return false;
    const nombre = estadoActual?.nombre || 'este archivo';
    if (confirma) {
        const respuesta = await modalOpciones('Confirmar guardado',
            '¿Guardar los cambios en ' + nombre + '? Se sobrescribirá el archivo original.', [
            { valor: 'guardar', texto: 'Guardar', primario: true },
            { valor: 'cancelar', texto: 'Cancelar' }
        ]);
        if (respuesta !== 'guardar') return false;
    }
    edicion.guardando = true;
    edicion.estado.textContent = 'Guardando…';
    edicion.estado.classList.remove('cambiado');
    try {
        const texto = normalizarEOL(edicion.area.value, edicion.eol);
        const respuesta = await fetch('/guardar-texto', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            cache: 'no-store',
            body: JSON.stringify({ id: estadoActual.archivoId || '', texto })
        });
        const datos = await respuesta.json();
        if (!respuesta.ok || !datos.ok) throw new Error(datos.mensaje || 'HTTP ' + respuesta.status);
        if (datos.archivoId) estadoActual.archivoId = datos.archivoId;
        if (datos.tam != null) estadoActual.tam = datos.tam;
        edicion.base = edicion.area.value;
        edicion.estado.textContent = 'Guardado correctamente';
        toast('Cambios guardados en ' + nombre);
        return true;
    } catch (error) {
        edicion.estado.textContent = 'No se pudo guardar: ' + (error?.message || error);
        edicion.estado.classList.add('cambiado');
        toast('No se pudo guardar: ' + (error?.message || error));
        return false;
    } finally {
        edicion.guardando = false;
    }
}

async function abrirEdicion(estado) {
    if (!puedeEditar(estado)) return;
    const generacion = ++generacionVista;
    let datos;
    try { datos = await obtenerTexto(estado); }
    catch (error) { toast('No se pudo leer el archivo para editarlo: ' + (error?.message || error)); return; }
    if (generacion !== generacionVista) return;
    if (datos.recortado) { toast('Archivo mayor que 4 MB: edición desactivada para proteger el original.'); return; }
    detenerVisores();
    const texto = datos.texto;
    const eol = texto.includes('\r\n') ? '\r\n' : '\n';
    cuerpoVista().innerHTML = '<div class="v-editor"><div class="editor-barra">' +
        '<button type="button" class="primario" data-editor="guardar">' + iconoHtml('guardar') + '<span class="rotulo">Guardar</span></button>' +
        botonMas('editor', 'Opciones de edición') +
        panelMenu('editor', [
            { clave: 'cancelar', icono: 'cancelar', texto: 'Salir de edición' },
            { clave: 'info', icono: 'info', texto: 'Información del archivo' }
        ]) +
        '<span class="editor-estado">Sin cambios</span>' +
        '<span class="editor-aviso">Solo texto plano · Ctrl+S guarda</span></div>' +
        '<textarea spellcheck="false" autocapitalize="off" autocomplete="off" aria-label="Editor de texto"></textarea></div>';
    const caja = cuerpoVista();
    const area = caja.querySelector('textarea');
    const indicador = caja.querySelector('.editor-estado');
    area.value = texto.replace(/\r\n/g, '\n');
    edicion = { base: area.value, eol, area, estado: indicador, activo: true, bloqueada: false, guardando: false };
    area.addEventListener('input', () => {
        const cambiado = area.value !== edicion.base;
        indicador.textContent = cambiado ? 'Cambios sin guardar' : 'Sin cambios';
        indicador.classList.toggle('cambiado', cambiado);
    });
    area.addEventListener('keydown', ev => {
        if ((ev.ctrlKey || ev.metaKey) && !ev.altKey && (ev.key === 's' || ev.key === 'S')) {
            ev.preventDefault(); ev.stopPropagation();
            guardarEdicion(true);
        }
    }, true);
    caja.querySelector('[data-editor="guardar"]').addEventListener('click', () => guardarEdicion(true));
    conectarMenus(caja.querySelector('.editor-barra'), clave => {
        if (clave === 'cancelar') confirmarSalidaEdicion(() => salirDeEdicion());
        else if (clave === 'info') modalInfo(estadoActual);
    });
    sincronizarBarra();
    area.focus();
    avisarListo();
}

function origenRaw(estado) {
    const id = estado.archivoId || '';
    const sufijo = id ? '?id=' + encodeURIComponent(id) : '';
    return estado.zipi != null
        ? '/zipfile/' + estado.zipi + '/' + encodeURIComponent(estado.ext || '') + sufijo
        : '/raw/' + encodeURIComponent(estado.ext || '') + sufijo;
}

async function leerBytesAcotados(url, max) {
    const respuesta = await fetch(url, { headers: { Range: 'bytes=0-' + (max - 1) }, cache: 'no-store' });
    if (!respuesta.ok && respuesta.status !== 416) throw new Error('HTTP ' + respuesta.status);
    const buf = await respuesta.arrayBuffer();
    return new Uint8Array(buf);
}

function hexDe(bytes) {
    let salida = '';
    for (let fila = 0; fila < bytes.length; fila += 16) {
        const trozo = bytes.slice(fila, fila + 16);
        const offsets = fila.toString(16).padStart(8, '0');
        const hex = Array.from(trozo, b => b.toString(16).padStart(2, '0')).join(' ').padEnd(47, ' ');
        const ascii = Array.from(trozo, b => b >= 32 && b < 127 ? String.fromCharCode(b) : '.').join('');
        salida += offsets + '  ' + hex + '  |' + ascii + '|\n';
    }
    return salida;
}

function filaMeta(clave, valor) {
    if (valor == null || valor === '') return '';
    return '<div><strong>' + escapar(clave) + '</strong><span>' + escapar(String(valor)) + '</span></div>';
}

async function renderOriginal(estado, seguir = () => true) {
    const generacion = ++generacionVista;
    const vigente = () => generacion === generacionVista;
    const meta = [];
    meta.push(filaMeta('Archivo', estado.nombre));
    if (estado.ext) meta.push(filaMeta('Extensión', '.' + estado.ext));
    if (estado.tam != null) meta.push(filaMeta('Tamaño', tamHumano(estado.tam)));
    if (estado.modif) meta.push(filaMeta('Modificado', estado.modif));
    if (estado.formatoDetectado) meta.push(filaMeta('Formato detectado', estado.formatoDetectado));
    if (estado.deteccion) meta.push(filaMeta('Detección', estado.deteccion));
    if (estado.nivelTexto) meta.push(filaMeta('Compatibilidad', estado.nivelTexto));
    if (estado.ancho && estado.alto) meta.push(filaMeta('Dimensiones', estado.ancho + ' × ' + estado.alto + ' px'));
    if (estado.fotogramas > 1) meta.push(filaMeta('Fotogramas', estado.fotogramas));
    if (estado.formatoOriginal) meta.push(filaMeta('Formato original', estado.formatoOriginal));
    if (estado.zipNombre) meta.push(filaMeta('Dentro de', estado.zipNombre));
    const m3 = estado.meta3d;
    if (m3) {
        if (m3.formato) meta.push(filaMeta('Formato 3D', m3.formato));
        if (m3.triangulos != null) meta.push(filaMeta('Triángulos', m3.triangulos.toLocaleString('es')));
        if (m3.encabezado) meta.push(filaMeta('Encabezado', m3.encabezado));
        if (m3.unidades) meta.push(filaMeta('Unidades', m3.unidades));
        if (m3.min && m3.max) meta.push(filaMeta('Límites (bbox)',
            'min ' + m3.min.join(', ') + ' · max ' + m3.max.join(', ')));
    }
    const titulo = estado.modo === 'skin' ? 'Textura original de la skin'
        : estado.modo === 'modelo3d' ? (['gcode', 'gco', 'nc'].includes((estado.ext || '').toLowerCase()) ? 'G-code original' : 'Archivo 3D original')
        : estado.modo === 'imagenweb' ? 'Imagen original sin transformar'
        : estado.modo === 'markdown' ? 'Markdown original'
        : (estado.ext === 'csv' ? 'CSV original' : 'Contenido original');
    cuerpoVista().innerHTML = '<div class="original-panel">' +
        '<h2 class="original-titulo">' + escapar(titulo) + '</h2>' +
        '<p class="original-nota"></p>' +
        '<div class="original-meta">' + meta.join('') + '</div>' +
        '<div class="original-contenido"></div></div>';
    const cuerpo = cuerpoVista();
    const nota = cuerpo.querySelector('.original-nota');
    const contenido = cuerpo.querySelector('.original-contenido');
    try {
        if (estado.modo === 'imagenweb' || estado.modo === 'skin') {
            nota.textContent = estado.modo === 'skin'
                ? 'Textura PNG original tal como viene en el archivo, sin modelo 3D ni transformaciones.'
                : 'Imagen original sin rotar ni reflejar; usa la pestaña «Vista previa» para girarla.';
            const img = document.createElement('img');
            img.className = 'original-img';
            img.alt = 'Original de ' + (estado.nombre || 'archivo');
            img.src = estado.src || origen(estado);
            img.onload = () => {
                if (!vigente()) return;
                const extra = filaMeta('Píxeles originales', img.naturalWidth + ' × ' + img.naturalHeight + ' px');
                if (extra) cuerpo.querySelector('.original-meta').insertAdjacentHTML('beforeend', extra);
            };
            contenido.appendChild(img);
        } else if (estado.modo === 'markdown' || (estado.modo === 'hoja' && (estado.ext || '').toLowerCase() === 'csv')) {
            nota.textContent = 'Texto original del archivo, sin interpretar ni convertir.';
            const datos = await obtenerTexto(estado);
            if (!vigente()) return;
            const pre = document.createElement('pre');
            pre.className = 'original-pre';
            pre.textContent = datos.texto;
            if (datos.recortado) nota.textContent += ' (se muestran los primeros 4 MB)';
            contenido.appendChild(pre);
        } else if (estado.modo === 'modelo3d' &&
            ((estado.ext || '').toLowerCase() === 'gcode' || (estado.ext || '').toLowerCase() === 'gco' || (estado.ext || '').toLowerCase() === 'nc' || (m3 && m3.binario === false))) {
            nota.textContent = (estado.ext || '').toLowerCase() === 'gcode' || (estado.ext || '').toLowerCase() === 'gco' || (estado.ext || '').toLowerCase() === 'nc'
                ? 'Código G original (primeros 256 KB para no saturar la vista).'
                : 'Código fuente del STL ASCII (primeros 256 KB para no saturar la vista).';
            const bytes = await leerBytesAcotados(origenRaw(estado), 262144);
            if (!vigente()) return;
            const texto = new TextDecoder('utf-8', { fatal: false }).decode(bytes);
            const pre = document.createElement('pre');
            pre.className = 'original-pre';
            pre.textContent = texto;
            contenido.appendChild(pre);
        } else {
            nota.textContent = 'Metadatos y primeros 256 bytes del archivo original (vista acotada, sin ejecutar contenido).';
            const bytes = await leerBytesAcotados(origenRaw(estado), 256);
            if (!vigente()) return;
            const pre = document.createElement('pre');
            pre.className = 'original-pre original-hex';
            pre.textContent = bytes.length ? hexDe(bytes) : '(archivo vacío)';
            contenido.appendChild(pre);
        }
    } catch (error) {
        if (vigente()) {
            const aviso = document.createElement('div');
            aviso.className = 'original-error';
            aviso.textContent = 'No se pudo leer el original: ' + (error?.message || error);
            contenido.appendChild(aviso);
        }
    }
}

async function extraerCopiaZip(estado) {
    if (!puedeExtraerCopia(estado)) return;
    try {
        const respuesta = await fetch('/zip-extraer', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            cache: 'no-store',
            body: JSON.stringify({ id: estado.archivoId || '', i: estado.zipi,
                ext: estado.ext || '', nombre: estado.nombre || '' })
        });
        const datos = await respuesta.json();
        if (!respuesta.ok || !datos.ok) throw new Error(datos.mensaje || 'HTTP ' + respuesta.status);
        toast('Copia extraída: ' + (datos.nombre || 'archivo') + '. El ZIP original no se modifica.');
        enviarAlHost({ cmd: 'abrir-extraido', ruta: datos.ruta });
    } catch (error) {
        toast('No se pudo extraer la copia: ' + (error?.message || error));
    }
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
        volver.querySelector('.rotulo').textContent = 'Volver a ' + (estado.zipNombre || 'el comprimido');
        volver.title = 'Volver a la lista del comprimido';
        volver.onclick = () => enviarAlHost({ cmd: 'zip-volver' });
    } else if (estado.volverCarpeta) {
        volver.hidden = false;
        volver.querySelector('.rotulo').textContent = 'Volver a la carpeta';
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

// ---------- iconos: un archivo SVG propio por símbolo en /iconos/ ----------
function svgIcono(cat) {
    const mapa = { modelo: 'modelo3d' };
    return iconoHtml(mapa[cat] || cat || 'archivo', 'ico-grande');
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
        gcode: 'modelo', gco: 'modelo', nc: 'modelo',
        ttf: 'fuente', otf: 'fuente', woff: 'fuente', woff2: 'fuente',
        md: 'texto', txt: 'texto', log: 'texto', json: 'texto', xml: 'texto', html: 'texto', js: 'texto', py: 'texto', cs: 'texto', java: 'texto', css: 'texto'
    };
    return mapa[ext] || 'archivo';
}

// ---------- visores ----------

async function visorImagen(estado, seguir = () => true) {
    if (!seguir()) return;
    cuerpoVista().innerHTML = '<div class="v-imagen"><div class="imagen-herramientas" role="toolbar" aria-label="Transformar imagen">' +
        '<button type="button" data-accion="izquierda" title="Girar 90 grados a la izquierda" aria-label="Girar −90°">' + iconoHtml('girar-izquierda') + '<span class="rotulo">Girar −90°</span></button>' +
        '<button type="button" data-accion="derecha" title="Girar 90 grados a la derecha" aria-label="Girar +90°">' + iconoHtml('girar-derecha') + '<span class="rotulo">Girar +90°</span></button>' +
        botonMas('imagen', 'Más transformaciones') +
        panelMenu('imagen', [
            { clave: 'copiar', icono: 'copiar', texto: 'Copiar imagen', titulo: 'Copiar PNG al portapapeles' },
            { clave: 'guardar', icono: 'guardar', texto: 'Guardar como PNG', titulo: 'Descargar PNG' },
            { clave: 'horizontal', icono: 'reflejo-h', texto: 'Reflejo horizontal', titulo: 'Reflejo horizontal' },
            { clave: 'vertical', icono: 'reflejo-v', texto: 'Reflejo vertical', titulo: 'Reflejo vertical' },
            { clave: 'restablecer', icono: 'restablecer', texto: 'Restablecer imagen', titulo: 'Restablecer' },
            { clave: 'info', icono: 'info', texto: 'Información del archivo' }
        ]) + '</div>' +
        '<div class="imagen-lienzo"><img alt="Vista previa de ' + escapar(estado.nombre || 'imagen') + '"></div></div>';
    const barra = cuerpoVista().querySelector('.imagen-herramientas');
    const imagen = cuerpoVista().querySelector('img');
    await new Promise((resolve, reject) => {
        imagen.onload = () => resolve();
        imagen.onerror = () => reject(new Error('No se pudo decodificar la imagen con este motor'));
        imagen.src = estado.src || origen(estado);
        if (imagen.complete && imagen.naturalWidth > 0) resolve();
    });
    if (!seguir()) return;
    const previo = estado.__imgTransform || {};
    let giro = previo.giro || 0, horizontal = previo.horizontal || 1, vertical = previo.vertical || 1;
    function aplicar() {
        imagen.style.transform = 'rotate(' + giro + 'deg) scale(' + horizontal + ',' + vertical + ')';
        estado.__imgTransform = { giro, horizontal, vertical };
    }
    function ejecutar(accion) {
        switch (accion) {
            case 'izquierda': giro = (giro - 90 + 360) % 360; break;
            case 'derecha': giro = (giro + 90) % 360; break;
            case 'horizontal': horizontal *= -1; break;
            case 'vertical': vertical *= -1; break;
            case 'restablecer': giro = 0; horizontal = vertical = 1; break;
        }
        aplicar();
    }
    barra.querySelectorAll(':scope > button[data-accion]').forEach(b => b.addEventListener('click', () => ejecutar(b.dataset.accion)));
    conectarMenus(barra, clave => {
        if (clave === 'copiar') copiarImagen(imagen);
        else if (clave === 'guardar') guardarImagenPng(imagen, estado.nombre);
        else if (clave === 'info') modalInfo(estado);
        else ejecutar(clave);
    });
    aplicar();
}

async function imagenAblob(imagen) {
    const lienzo = document.createElement('canvas');
    lienzo.width = imagen.naturalWidth || 1;
    lienzo.height = imagen.naturalHeight || 1;
    const ctx = lienzo.getContext('2d');
    ctx.save();
    ctx.translate(lienzo.width / 2, lienzo.height / 2);
    ctx.transform(horizontalTag(imagen), 0, 0, verticalTag(imagen), 0, 0);
    ctx.rotate(giroTag(imagen) * Math.PI / 180);
    ctx.drawImage(imagen, -lienzo.width / 2, -lienzo.height / 2);
    ctx.restore();
    return new Promise((resolve, reject) => lienzo.toBlob(b => b ? resolve(b) : reject(new Error('No se pudo exportar PNG')), 'image/png'));
}
function giroTag(img) { const m = /rotate\((-?\d+)deg\)/.exec(img.style.transform || ''); return m ? Number(m[1]) : 0; }
function horizontalTag(img) { return (img.style.transform || '').includes('scale(-1,') ? -1 : 1; }
function verticalTag(img) { return (img.style.transform || '').includes(',-1)') ? -1 : 1; }

async function copiarImagen(imagen) {
    try {
        const blob = await imagenAblob(imagen);
        await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]);
        toast('Imagen copiada en formato PNG');
    } catch (e) {
        toast('No se pudo copiar la imagen: ' + (e && e.message || e));
    }
}

async function guardarImagenPng(imagen, nombre) {
    try {
        const blob = await imagenAblob(imagen);
        const url = URL.createObjectURL(blob);
        const enlace = document.createElement('a');
        const base = String(nombre || 'imagen').replace(/\.[^.]+$/, '');
        enlace.href = url;
        enlace.download = base + '.png';
        document.body.appendChild(enlace);
        enlace.click();
        enlace.remove();
        setTimeout(() => URL.revokeObjectURL(url), 5000);
        toast('PNG guardado: ' + base + '.png');
    } catch (e) {
        toast('No se pudo guardar el PNG: ' + (e && e.message || e));
    }
}

async function visorMedia(estado, seguir = () => true) {
    const { Reproductor } = await import('/app/media/Reproductor.js');
    if (!seguir()) return;
    new Reproductor(estado, cuerpoVista(), origen(estado));
}

function visorPdf(estado) {
    cuerpoVista().innerHTML = '<div class="v-pdf"><iframe src="' + origen(estado) + '" title="pdf"></iframe></div>';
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
    const rotulo = boton.querySelector('.menu-texto') || boton.querySelector('.rotulo') || boton;
    rotulo.textContent = 'Copiado';
    setTimeout(() => { rotulo.textContent = 'Copiar'; }, 1300);
}

async function visorTexto(estado, destino = cuerpoVista(), seguir = () => true) {
    const datos = await obtenerTexto(estado);
    if (!seguir()) return;
    const texto = datos.texto;
    destino.innerHTML = '<div class="v-codigo"><div class="codigo-herramientas"><div class="cod-buscar-caja">' + iconoHtml('buscar', 'cod-buscar-ico') + '<input type="search" placeholder="Buscar en el código" aria-label="Buscar en el código" autocomplete="off" spellcheck="false"><span class="cod-buscar-linea" aria-hidden="true"></span></div>' +
        '<span class="cod-conteo" role="status"></span><span class="cod-espacio"></span>' +
        botonMas('codigo', 'Herramientas de código') +
        panelMenu('codigo', [
            { clave: 'siguiente', icono: 'adelante', texto: 'Siguiente coincidencia' },
            { clave: 'envolver', icono: 'envolver', texto: 'Ajustar líneas' },
            { clave: 'copiar', icono: 'copiar', texto: 'Copiar código' },
            { clave: 'editor', icono: 'editor-externo', texto: 'Abrir en Visual Studio Code' }
        ]) + '</div><div class="codigo-aviso"></div><pre><code></code></pre></div>';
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
    conectarMenus(caja.querySelector('.codigo-herramientas'), clave => {
        if (clave === 'siguiente') buscar(true);
        else if (clave === 'copiar') copiarCodigo(texto, caja.querySelector('[data-menu-accion="copiar"]'));
        else if (clave === 'envolver') {
            caja.classList.toggle('envolver');
            caja.querySelector('[data-menu-accion="envolver"] .menu-texto').textContent =
                caja.classList.contains('envolver') ? 'Sin ajuste de líneas' : 'Ajustar líneas';
        } else if (clave === 'editor') {
            try { window.chrome?.webview?.postMessage({ cmd: 'abrir-editor' }); } catch (e) { }
        }
    });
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
    cuerpoVista().innerHTML = '<div class="v-html"><div class="html-aviso">Vista estática aislada: JavaScript, formularios y red desactivados. Abre Código para ver la fuente o Dividir para ver ambas.</div><div class="html-contenido"></div></div>';
    cuerpoVista().querySelector('.html-contenido').appendChild(crearMarcoHtml(estado));
}

async function dividirHtml(estado) {
    cuerpoVista().innerHTML = '<div class="v-html-dividido"><section><div class="html-seccion">Página</div><div class="html-lado"></div></section><section><div class="html-seccion">Código fuente</div><div class="codigo-lado"></div></section></div>';
    cuerpoVista().querySelector('.html-lado').appendChild(crearMarcoHtml(estado));
    await visorTexto(estado, cuerpoVista().querySelector('.codigo-lado'));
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
    cuerpoVista().innerHTML = '<div class="v-markdown"></div>';
    const caja = cuerpoVista().firstChild;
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
    if (estado.__docxTexto) {
        let parrafos = '';
        for (const p of (estado.textoDocx || [])) parrafos += '<p>' + escapar(p) + '</p>';
        cuerpoVista().innerHTML = '<div class="v-docx-texto"><div class="aviso-propio">Texto rápido · visor propio de Vistia</div>' +
            '<div class="docx-parrafos">' + (parrafos || '<p>Sin texto extraíble</p>') + '</div></div>';
        avisarListo();
        return;
    }
    // Por defecto se muestra el documento con su formato real: páginas, colores,
    // tablas, imágenes, encabezados y estilos, como al abrirlo en Word pero sin arrancar Word.
    await renderDocxCompleto(estado, seguir);
}

async function renderDocxCompleto(estado, seguir = () => true) {
    if (!seguir()) return;
    cuerpoVista().innerHTML = '<div class="v-docx"><div class="docx-barra"><span>' + iconoHtml('documento') +
        ' Documento con formato · ' + escapar(estado.nombre || 'Word') + '</span><button type="button" data-docx="texto">Texto rápido</button>' +
        '<button type="button" data-docx="info">Información</button></div><div class="docx-paginas"></div></div>';
    const caja = cuerpoVista().querySelector('.docx-paginas');
    cuerpoVista().querySelector('[data-docx="texto"]').onclick = () => {
        estado.__docxTexto = true; sincronizarBarra(); visorDocx(estado);
    };
    cuerpoVista().querySelector('[data-docx="info"]').onclick = () => modalInfo(estado);
    try {
        const respuesta = await fetch(origen(estado));
        if (!respuesta.ok) throw new Error('No se pudo leer el documento (HTTP ' + respuesta.status + ')');
        const buf = await respuesta.arrayBuffer();
        if (!seguir()) return;
        await window.docx.renderAsync(buf, caja);
        avisarListo();
    } catch (error) {
        if (!seguir()) return;
        if (estado.textoDocx && estado.textoDocx.length) {
            estado.__docxTexto = true;
            visorDocx(estado, seguir);
            toast('Formato no disponible: se muestra el texto completo');
        } else tarjetaError(estado, error);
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
    cuerpoVista().innerHTML = '<div class="v-hoja"><div class="hoja-tabs"></div><div class="hoja-contenido"></div></div>';
    const tabs = cuerpoVista().querySelector('.hoja-tabs');
    const contenido = cuerpoVista().querySelector('.hoja-contenido');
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
    cuerpoVista().innerHTML = '<div class="v-sqlite"><div class="sqlite-tabs"></div><div class="sqlite-meta"></div><div class="sqlite-contenido"></div><div class="sqlite-pagina"><button type="button" class="sqlite-prev">Anterior</button><button type="button" class="sqlite-next">Siguiente</button></div></div>';
    const tabs = cuerpoVista().querySelector('.sqlite-tabs');
    const meta = cuerpoVista().querySelector('.sqlite-meta');
    const contenido = cuerpoVista().querySelector('.sqlite-contenido');
    const prev = cuerpoVista().querySelector('.sqlite-prev');
    const next = cuerpoVista().querySelector('.sqlite-next');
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
        cuerpoVista().innerHTML = '<div class="v-pptx-texto"><div class="aviso-propio">Láminas al instante · visor propio de Vistia</div>' +
            '<button class="boton-formato" type="button">Ver las diapositivas</button><div class="laminas">' + listado + '</div></div>';
        cuerpoVista().querySelector('.boton-formato').onclick = () => renderPptxCompleto(estado);
        avisarListo();
        return;
    }
    await renderPptxCompleto(estado, seguir);
}

async function renderPptxCompleto(estado, seguir = () => true) {
    if (!seguir()) return;
    cuerpoVista().innerHTML = '<div class="v-pptx"></div>';
    const caja = cuerpoVista().firstChild;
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
        cuerpoVista().innerHTML = '<div class="v-tarjeta"><div class="tarjeta">' + svgIcono('presentacion') +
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
            cuerpoVista().innerHTML = '<div class="v-psd"><div class="psd-aviso">Vistia · visor propio de Photoshop (.psd)</div></div>';
            const caja = cuerpoVista().querySelector('.v-psd');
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
            cuerpoVista().innerHTML = '<div class="v-pptx-texto"><div class="aviso-propio">Este PSD no trae imagen combinada; capas detectadas con el visor propio de Vistia</div>' +
                '<button class="boton-formato">Abrir con tu editor (Enter)</button><div class="laminas">' + listado + '</div></div>';
            cuerpoVista().querySelector('.boton-formato').onclick = () => {
                try { window.chrome?.webview?.postMessage({ cmd: 'abrir' }); } catch (e) { }
            };
        }
        avisarListo();
    } catch (e) {
        tarjetaError(estado, e);
    }
}

async function visorZip(estado, seguir = () => true) {
    const generacion = ++generacionVista;
    const vigente = () => generacion === generacionVista;
    if (estado.error) {
        cuerpoVista().innerHTML = '<div class="v-tarjeta"><div class="tarjeta">' + svgIcono('comprimido') +
            '<div class="n">No se pudo abrir el comprimido</div><div class="d">' + escapar(estado.error) + '</div></div></div>';
        return;
    }
    cuerpoVista().innerHTML =
        '<div class="v-zip"><div class="zip-cab"></div><div class="zip-ruta"></div>' +
        '<div class="zip-lista"><table><thead><tr><th>Entrada</th><th>Tamaño</th><th>Comprimido</th></tr></thead><tbody></tbody></table></div></div>';
    if (estado.mc) {
        try {
            const modulo = await import('/app/minecraft.js');
            if (!vigente()) return;
            const lista = cuerpoVista().querySelector('.zip-lista');
            const panel = modulo.crearMinecraftPanel(estado, lista);
            if (panel) cuerpoVista().querySelector('.v-zip').insertBefore(panel, lista);
        } catch (e) {
            enviarAlHost({ cmd: 'jserror', msg: 'Minecraft: ' + String((e && e.message) || e) });
        }
    }
    function agruparPlano(prefijo) {
        const carpetas = new Map();
        const archivos = [];
        for (const f of (estado.filas || [])) {
            const normal = String(f.n || '').replace(/\\/g, '/');
            if (prefijo && !normal.startsWith(prefijo)) continue;
            const resto = prefijo ? normal.slice(prefijo.length) : normal;
            if (!resto) continue;
            const barra = resto.indexOf('/');
            if (barra >= 0) {
                const seg = resto.slice(0, barra);
                if (seg) carpetas.set(seg, prefijo + seg + '/');
                continue;
            }
            if (f.m === 1 || /[\\\/]$/.test(normal)) {
                carpetas.set(resto, prefijo + resto + '/');
                continue;
            }
            archivos.push({ ...f, n: resto });
        }
        return { subcarpetas: Array.from(carpetas, ([n, r]) => ({ n, r })).sort((a, b) =>
            a.n.localeCompare(b.n, 'es', { sensitivity: 'base' })), filas: archivos };
    }
    function pintarMigas(carpeta) {
        const z = cuerpoVista().querySelector('.zip-ruta');
        const partes = carpeta.split('/').filter(Boolean);
        let html = '<button type="button" data-r="" class="' + (carpeta ? '' : 'actual') + '">Raíz del comprimido</button>';
        let acum = '';
        partes.forEach((p, i) => {
            acum += p + '/';
            html += '<span class="zip-sep" aria-hidden="true">/</span>' +
                '<button type="button" data-r="' + escapar(acum) + '" class="' + (i === partes.length - 1 ? 'actual' : '') + '">' + escapar(p) + '</button>';
        });
        if (carpeta) html += '<button type="button" data-subir="1" title="Subir un nivel">↑ Subir</button>';
        z.innerHTML = html;
        z.querySelectorAll('button[data-r]').forEach(b => {
            if (b.classList.contains('actual')) return;
            b.addEventListener('click', () => cargar(b.dataset.r || ''));
        });
        const subir = z.querySelector('button[data-subir]');
        if (subir) subir.addEventListener('click', () => {
            const recorte = carpeta.replace(/\/$/, '');
            const ultima = recorte.lastIndexOf('/');
            cargar(ultima < 0 ? '' : carpeta.slice(0, ultima + 1));
        });
    }
    async function cargar(carpeta) {
        let subcarpetas = [], filas = [], parcial = false, local = false;
        try {
            const url = '/zip-carpeta?carpeta=' + encodeURIComponent(carpeta) +
                (estado.archivoId ? '&id=' + encodeURIComponent(estado.archivoId) : '');
            const respuesta = await fetch(url, { cache: 'no-store' });
            if (!respuesta.ok) throw new Error('HTTP ' + respuesta.status);
            const datos = await respuesta.json();
            if (datos.error) throw new Error(datos.error);
            subcarpetas = datos.subcarpetas || [];
            filas = datos.filas || [];
            parcial = !!datos.parcial;
        } catch (e) {
            local = true;
            const g = agruparPlano(carpeta);
            subcarpetas = g.subcarpetas;
            filas = g.filas;
        }
        if (!vigente()) return;
        let html = '';
        for (const c of subcarpetas) {
            html += '<tr class="fila-carpeta" tabindex="0" role="button" aria-label="Abrir carpeta ' + escapar(c.n) +
                '" data-r="' + escapar(c.r) + '"><td>' + svgIcono('carpeta') + escapar(c.n) +
                '</td><td>Carpeta</td><td></td></tr>';
        }
        for (const f of filas) {
            const clicable = f.i != null && f.s !== 0 && !f.a && f.m !== 1;
            const aviso = f.a ? ' <span class="zip-bloqueada">' + escapar(f.a) + '</span>' : '';
            html += '<tr class="' + (clicable ? 'fila-abrir' : (f.a ? 'fila-bloqueada' : '')) + '"' +
                (clicable ? ' tabindex="0" role="button" aria-label="Abrir ' + escapar(carpeta + f.n) +
                    '" data-i="' + f.i + '" data-e="' + escapar(f.e) + '" data-n="' + escapar(carpeta + f.n) + '"' : '') +
                '><td>' + escapar(f.n) + aviso + '</td><td>' + tamHumano(f.t) + '</td><td>' + tamHumano(f.c) + '</td></tr>';
        }
        const cab = cuerpoVista().querySelector('.zip-cab');
        cab.textContent = (estado.totalParcial ? 'Al menos ' : '') + escapar(estado.total) + ' entradas · descomprimido ' +
            tamHumano(estado.des) + ' · comprimido ' + tamHumano(estado.com) +
            ' · esta carpeta: ' + subcarpetas.length + ' carpetas, ' + filas.length + ' archivos' +
            (estado.inseguras > 0 ? ' · ' + estado.inseguras + ' rutas bloqueadas' : '') +
            (parcial || local || estado.omitidas > 0 ? ' · índice parcial' : '') +
            ' · lectura directa máxima 64 MB, sin extraer al disco';
        cuerpoVista().querySelector('.zip-lista tbody').innerHTML = html || '<tr><td colspan="3">Carpeta vacía</td></tr>';
        pintarMigas(carpeta);
        const abrir = tr => enviarAlHost({ cmd: 'zip-abrir', i: parseInt(tr.dataset.i, 10),
            ext: tr.dataset.e || '', nombre: tr.dataset.n || '' });
        cuerpoVista().querySelectorAll('tr.fila-abrir').forEach(tr => {
            tr.onclick = () => abrir(tr);
            tr.onkeydown = ev => { if (ev.key === 'Enter' || ev.key === ' ') { ev.preventDefault(); abrir(tr); } };
        });
        cuerpoVista().querySelectorAll('tr.fila-carpeta').forEach(tr => {
            const entrar = () => cargar(tr.dataset.r || '');
            tr.onclick = entrar;
            tr.onkeydown = ev => { if (ev.key === 'Enter' || ev.key === ' ') { ev.preventDefault(); entrar(); } };
        });
    }
    await cargar('');
}

function visorCarpeta(estado) {
    const lista = estado.items || [];
    let filas = '';
    for (const it of lista) {
        const mini = it.t
            ? '<img src="' + it.t + '" alt="" loading="lazy">'
            : svgIcono(it.cat);
        const nombre = escapar(it.n || '');
        const esDir = it.m === 1;
        filas += '<button type="button" class="item-car" data-n="' + nombre + '" data-cat="' + escapar(it.cat || 'archivo') +
            '" data-dir="' + (esDir ? '1' : '0') + '" data-tam="' + (it.tam || 0) + '" title="' + nombre + '">' +
            '<span class="mini">' + mini + '</span>' +
            '<span class="nom">' + nombre + '</span>' +
            '<span class="peso">' + (esDir ? 'Carpeta' : tamHumano(it.tam)) + '</span></button>';
    }
    cuerpoVista().innerHTML = '<div class="v-carpeta-doble">' +
        '<div class="carpeta-lista"><div class="carpeta-cab">' + iconoHtml('carpeta') +
        ' ' + escapar(estado.nombre || 'Carpeta') + ' · ' + lista.length + ' elementos</div>' +
        '<div class="carpeta-archivos">' + (filas || '<div class="aviso-carga">Carpeta vacía</div>') + '</div></div>' +
        '<div class="carpeta-vista"><div class="carpeta-vista-cab"></div><div class="carpeta-vista-cuerpo"></div></div></div>';
    const contenedor = cuerpoVista();
    const cab = contenedor.querySelector('.carpeta-vista-cab');
    const cuerpo = contenedor.querySelector('.carpeta-vista-cuerpo');
    function abrirCompleto(nombre) {
        enviarAlHost({ cmd: 'carpeta-abrir', nombre: nombre || '' });
    }
    async function previsualizar(item) {
        const nombre = item.dataset.n || '';
        const esDir = item.dataset.dir === '1';
        const peso = Number(item.dataset.tam || 0);
        const cat = item.dataset.cat || 'archivo';
        const url = '/carpeta-archivo?nombre=' + encodeURIComponent(nombre) +
            (estado.archivoId ? '&id=' + encodeURIComponent(estado.archivoId) : '');
        cab.innerHTML = svgIcono(cat) + '<div><strong>' + escapar(nombre) + '</strong><span>' +
            (esDir ? 'Carpeta · doble clic para entrar' : tamHumano(peso) + (item.dataset.cat ? ' · ' + escapar(cat) : '')) +
            '</span></div><button type="button" data-accion="abrir-item">Abrir vista completa</button>' +
            '<button type="button" data-accion="info-item">Información</button>';
        cab.querySelector('[data-accion="abrir-item"]').onclick = () => abrirCompleto(nombre);
        cab.querySelector('[data-accion="info-item"]').onclick = () => modalInfo({
            ...estado, modo: esDir ? 'carpeta' : cat, nombre, ext: (nombre.match(/\.([^.]+)$/) || [])[1] || '',
            tam: peso, cat, items: esDir ? [] : undefined
        });
        cuerpo.innerHTML = '<div class="aviso-carga">Preparando vista rápida…</div>';
        if (esDir) {
            cuerpo.innerHTML = '<div class="carpeta-vista-vacia">' + iconoHtml('carpeta') +
                '<p>Esta carpeta contiene archivos. Pulsa «Abrir vista completa» o doble clic para explorarla.</p></div>';
            return;
        }
        const ext = (nombre.match(/\.([^.]+)$/) || [])[1] || '';
        const visual = ['png', 'jpg', 'jpeg', 'gif', 'webp', 'bmp', 'svg', 'ico', 'avif'].includes(ext.toLowerCase());
        if (visual) {
            cuerpo.innerHTML = '<div class="carpeta-vista-img"><img src="' + url + '" alt="' + escapar(nombre) + '"></div>';
            return;
        }
        try {
            const r = await fetch(url, { headers: { Range: 'bytes=0-524287' }, cache: 'no-store' });
            if (!r.ok) throw new Error('HTTP ' + r.status);
            const texto = await r.text();
            if (ext.toLowerCase() === 'md') {
                cuerpo.innerHTML = '<div class="v-markdown carpeta-md">' + limpiarHtmlMarkdown(window.marked.parse(texto)) + '</div>';
            } else if (ext.toLowerCase() === 'json') {
                try { cuerpo.innerHTML = '<pre class="original-pre">' + escapar(JSON.stringify(JSON.parse(texto), null, 2)) + '</pre>'; }
                catch { cuerpo.innerHTML = '<pre class="original-pre">' + escapar(texto) + '</pre>'; }
            } else {
                cuerpo.innerHTML = '<pre class="original-pre">' + escapar(texto) + '</pre>';
            }
            const aviso = document.createElement('div');
            aviso.className = 'carpeta-vista-nota';
            aviso.textContent = 'Vista rápida dentro de la carpeta · los archivos no se modifican';
            cuerpo.appendChild(aviso);
        } catch (e) {
            cuerpo.innerHTML = '<div class="carpeta-vista-vacia">' + iconoHtml('archivo') +
                '<p>Vista rápida no disponible para este archivo. Pulsa «Abrir vista completa».</p></div>';
        }
    }
    contenedor.querySelectorAll('button.item-car').forEach(boton => {
        boton.addEventListener('click', () => {
            contenedor.querySelectorAll('button.item-car').forEach(x => x.classList.remove('seleccionado'));
            boton.classList.add('seleccionado');
            previsualizar(boton);
        });
        boton.addEventListener('dblclick', () => abrirCompleto(boton.dataset.n));
    });
    if (contenedor.querySelector('button.item-car')) {
        const primero = contenedor.querySelector('button.item-car');
        primero.classList.add('seleccionado');
        previsualizar(primero);
    } else {
        cab.innerHTML = iconoHtml('carpeta') + ' <strong>Carpeta vacía</strong>';
        cuerpo.innerHTML = '<div class="carpeta-vista-vacia">No hay elementos para mostrar</div>';
    }
}

async function visorFuente(estado, seguir = () => true) {
    const familia = 'VistiaVistaFuente';
    cuerpoVista().innerHTML = '<div class="v-fuente">' +
        '<div class="fuente-etiqueta">Vista previa de la fuente · ' + escapar((estado.ext || '').toLowerCase()) + '</div>' +
        '<div class="muestra1">AaBbCcDdEeFf 0123456789</div>' +
        '<div class="muestra1 fuente-acento">áéíóú ÁÉÍÓÚ ñÑ üÜ ¿? ¡!</div>' +
        '<hr><div class="muestra2">El trazo se ve nítido en Vistia.</div>' +
        '<div class="muestra2 fuente-cursiva">Vista previa de la fuente ' + escapar(estado.nombre || '') + '</div>' +
        '<hr><div class="muestra3">ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz 0123456789 !@#%*()[]{} - _ = + / &amp;</div>' +
        '</div>';
    const caja = cuerpoVista().firstChild;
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
        cuerpoVista().innerHTML = '<div class="v-tarjeta"><div class="tarjeta">' + svgIcono(cat) +
            '<div class="n">No se pudo mostrar ' + escapar(estado.nombre || 'el archivo') + '</div>' +
            '<div class="d">' + escapar(estado.error) + '</div><div class="pista">Pulsa Enter para abrirlo con su aplicación</div></div></div>';
        return;
    }
    cuerpoVista().innerHTML = '<div class="v-tarjeta"><div class="tarjeta">' + svgIcono(cat) +
        '<div class="n">' + escapar(estado.nombre) + '</div>' +
        '<div class="d">' + (estado.ext ? escapar(estado.ext.toUpperCase()) + ' · ' : '') + tamHumano(estado.tam) +
        (estado.modif ? ' · modificado ' + escapar(estado.modif) : '') + '</div>' +
        '<div class="pista">Enter abre con su aplicación · Espacio cierra</div></div></div>';
}

function tarjetaError(estado, err) {
    cuerpoVista().innerHTML = '<div class="v-tarjeta"><div class="tarjeta">' + svgIcono('archivo') +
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
    window.__mediaMenu = null;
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

function aplicarEstado(estado) {
    detenerVisores();
    estadoActual = estado;
    edicion = null;
    estadoPendiente = null;
    pantalla.replaceChildren();
    ejecutarVista(() => mostrarEstado(estadoActual), estadoActual);
}

function recibirEstadoDelHost(entrante) {
    try { window.chrome?.webview?.postMessage({ cmd: 'estado-recibido', modo: entrante.modo }); } catch (e) { }
    if (hayCambiosSinGuardar()) {
        // El host ya cambió el archivo activo: guardar aquí sobrescribiría el nuevo.
        if (edicion) edicion.bloqueada = true;
        sincronizarBarra();
        estadoPendiente = entrante;
        modalOpciones('Cambios sin guardar',
            'Hay cambios sin guardar en ' + (estadoActual?.nombre || 'el archivo anterior') +
            '. El visor ya abrió ' + (entrante.nombre || 'otro archivo') +
            ', así que el texto anterior no se puede guardar desde aquí.', [
            { valor: 'descartar', texto: 'Descartar y ver el nuevo archivo', primario: true },
            { valor: 'permanecer', texto: 'Seguir viendo el texto sin guardar' }
        ]).then(opcion => {
            if (opcion === 'descartar') { edicion = null; estadoPendiente = null; aplicarEstado(entrante); }
        });
        return;
    }
    aplicarEstado(entrante);
}

try {
    window.chrome?.webview?.addEventListener('message', ev => {
        const d = ev.data || {};
        if (d.cmd === 'toggle' && window.__alternarMedia) window.__alternarMedia();
        if (d.cmd === 'media-tecla' && d.tecla && window.__mediaTecla) window.__mediaTecla(String(d.tecla));
        if (d.cmd === 'stop') detenerVisores();
        if (d.cmd === 'estado' && d.estado) {
            recibirEstadoDelHost(d.estado);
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
            const boton = cuerpoVista().querySelector('[data-accion="' + d.accion + '"]');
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
    insignia.querySelector('.rotulo').textContent = estado.nivelTexto + (estado.formatoDetectado ? ' · ' + estado.formatoDetectado : '');
    insignia.title = (estado.deteccion || '') + (estado.avisoCompatibilidad ? '\n' + estado.avisoCompatibilidad : '');
}

async function mostrarEstado(estado, conservarMarco = false) {
    const generacion = ++generacionVista;
    const seguir = () => generacion === generacionVista;
    document.body.className = estado.tema === 'oscuro' ? 'tema-oscuro' : 'tema-claro';
    actualizarCompatibilidad(estado);
    aplicarNav(estado.nav);
    actualizarVolver(estado);
    if (!conservarMarco || !vistaMarco) prepararMarco(estado);
    else vistaMarco.estado = estado;
    if (vistaMarco.pestana === 'original' && vistaMarco.original) {
        await renderOriginal(estado, seguir);
        return;
    }
    switch (estado.modo) {
        case 'imagenweb': await visorImagen(estado, seguir); break;
        case 'media': await visorMedia(estado, seguir); break;
        case 'skin': { const m = await import('/app/skin.js'); if (!seguir()) return; await m.initSkin(estado, cuerpoVista(), seguir); break; }
        case 'pdf': if (seguir()) visorPdf(estado); break;
        case 'html': if (seguir()) visorHtml(estado); break;
        case 'texto': await visorTexto(estado, cuerpoVista(), seguir); break;
        case 'markdown': await visorMarkdown(estado, seguir); break;
        case 'docx': await visorDocx(estado, seguir); break;
        case 'hoja': await visorHoja(estado, seguir); break;
        case 'sqlite': await visorSqlite(estado, seguir); break;
        case 'presentacion': await visorPptx(estado, seguir); break;
        case 'zip': await visorZip(estado, seguir); break;
        case 'carpeta': if (seguir()) visorCarpeta(estado); break;
        case 'fuente': await visorFuente(estado, seguir); break;
        case 'modelo3d': {
            const ext3d = (estado.ext || '').toLowerCase();
            if (ext3d === 'gcode' || ext3d === 'gco' || ext3d === 'nc') {
                const m = await import('/app/gcode.js');
                if (!seguir()) return;
                await m.initGcode(estado, cuerpoVista(), seguir);
            } else {
                const m = await import('/app/modelo.js');
                if (!seguir()) return;
                await m.initModelo(estado, cuerpoVista(), seguir);
            }
            break;
        }
        case 'psd': await visorPsd(estado, seguir); break;
        default: if (seguir()) visorTarjeta(estado); break;
    }
}

// Puente mínimo para automatización y verificación del visor dentro de Vistia.
window.__vistia = Object.freeze({
    codigo: () => visorTexto(estadoActual),
    dividir: () => dividirHtml(estadoActual),
    pagina: () => visorHtml(estadoActual),
    estado: () => estadoActual,
    pestana: nombre => cambiarPestana(nombre),
    editar: () => abrirEdicion(estadoActual),
    guardar: () => guardarEdicion(true),
    recibir: estado => aplicarEstado(estado),
    cambiarArchivo: recibirEstadoDelHost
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
