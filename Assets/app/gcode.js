// Visor 3D de trayectorias G-code (.gcode, .gco, .nc) con three.js
import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';

function escapar(s) {
    return String(s).replace(/[&<>"']/g, c => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[c]));
}

function urlGcode(estado) {
    const id = estado.archivoId || '';
    const sufijo = id ? '?id=' + encodeURIComponent(id) : '';
    const base = estado.zipi != null
        ? '/zipfile/' + estado.zipi + '/' + encodeURIComponent(estado.ext || 'gcode')
        : '/raw/' + encodeURIComponent(estado.ext || 'gcode');
    return base + sufijo;
}

function analizar(texto, maxSegmentos) {
    let x = 0, y = 0, z = 0, e = 0;
    let relXYZ = false, relE = false, inches = false, avance = 1800;
    const pos = [], col = [];
    let capas = 0, segmentos = 0, filamento = 0, segundos = 0;
    let ultimaZ = NaN;
    let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity, minZ = Infinity, maxZ = -Infinity;
    const extruidos = [];
    const todos = [];
    const color = new THREE.Color();

    const lineas = texto.split(/\r?\n/);
    for (let n = 0; n < lineas.length; n++) {
        let linea = lineas[n].replace(/\([^)]*\)/g, '');
        const comentario = linea.indexOf(';');
        if (comentario >= 0) linea = linea.slice(0, comentario);
        linea = linea.trim();
        if (!linea) continue;
        const trozos = linea.split(/[ \t]+/);
        let movimiento = false;
        let nx = null, ny = null, nz = null, ne = null, nf = null;
        for (const token of trozos) {
            if (!token || token.length < 2) continue;
            const letra = token[0].toUpperCase();
            const valor = Number(token.slice(1));
            if (!Number.isFinite(valor)) continue;
            if (letra === 'G') {
                const g = Math.trunc(valor);
                if (g === 90) relXYZ = false;
                else if (g === 91) relXYZ = true;
                else if (g === 0 || g === 1 || g === 2 || g === 3) movimiento = true;
                else if (g === 20) inches = true;
                else if (g === 21) inches = false;
            } else if (letra === 'M') {
                const m = Math.trunc(valor);
                if (m === 82) relE = false;
                else if (m === 83) relE = true;
            } else if (letra === 'X') nx = valor;
            else if (letra === 'Y') ny = valor;
            else if (letra === 'Z') nz = valor;
            else if (letra === 'E') ne = valor;
            else if (letra === 'F') nf = valor;
        }
        const factor = inches ? 25.4 : 1;
        if (nf != null && nf > 0) avance = nf * factor;
        const x2 = nx == null ? x : (relXYZ ? x + nx * factor : nx * factor);
        const y2 = ny == null ? y : (relXYZ ? y + ny * factor : ny * factor);
        const z2 = nz == null ? z : (relXYZ ? z + nz * factor : nz * factor);
        const e2 = ne == null ? e : (relE ? e + ne * factor : ne * factor);
        if (movimiento) {
            const dist = Math.hypot(x2 - x, y2 - y, z2 - z);
            segundos += dist / Math.max(1, avance) * 60;
            minX = Math.min(minX, x2); maxX = Math.max(maxX, x2);
            minY = Math.min(minY, y2); maxY = Math.max(maxY, y2);
            minZ = Math.min(minZ, z2); maxZ = Math.max(maxZ, z2);
        }
        if (movimiento && segmentos < maxSegmentos) {
            const extruye = e2 > e + 0.0001;
            if (extruye) {
                filamento += e2 - e;
                if (Number.isNaN(ultimaZ) || Math.abs(z2 - ultimaZ) > 0.01) { capas++; ultimaZ = z2; }
                extruidos.push([x, y, z, x2, y2, z2, z2]);
                segmentos++;
            } else todos.push([x, y, z, x2, y2, z2]);
        }
        x = x2; y = y2; z = z2; e = e2;
    }
    const elegidos = extruidos.length ? extruidos : todos.slice(0, maxSegmentos);
    const rango = maxZ > minZ ? maxZ - minZ : 1;
    for (const s of elegidos) {
        pos.push(s[0], s[1], s[2], s[3], s[4], s[5]);
        if (extruidos.length) {
            const t = Math.min(1, Math.max(0, (s[6] - minZ) / rango));
            color.setHSL(0.11 + t * 0.42, 0.78, 0.58);
        } else color.setRGB(0.55, 0.6, 0.65);
        col.push(color.r, color.g, color.b, color.r, color.g, color.b);
    }
    return { posiciones: new Float32Array(pos), colores: new Float32Array(col),
        capas, segmentos: elegidos.length, filamento: Math.round(filamento * 10) / 10,
        tiempoSeg: Math.round(segundos),
        min: Number.isFinite(minX) ? [minX, minY, minZ] : null,
        max: Number.isFinite(maxX) ? [maxX, maxY, maxZ] : null,
        recortado: extruidos.length >= maxSegmentos || lineas.length >= 250000 };
}

export async function initGcode(estado, contenedor, esActual = () => true) {
    if (!esActual()) return;
    const oscuro = estado.tema === 'oscuro';
    const fondo = oscuro ? 0x0D0E0F : 0xF3F4F1;
    let respuesta;
    try {
        respuesta = await fetch(urlGcode(estado), {
            headers: { Range: 'bytes=0-16777215' }, cache: 'no-store'
        });
    } catch (err) {
        if (!esActual()) return;
        mostrarError(contenedor, 'No se pudo leer el G-code: ' + (err && err.message || err));
        return;
    }
    if (!respuesta.ok && respuesta.status !== 416) {
        if (!esActual()) return;
        mostrarError(contenedor, 'No se pudo leer el G-code (HTTP ' + respuesta.status + ')');
        return;
    }
    const texto = await respuesta.text();
    if (!esActual()) return;
    const datos = analizar(texto, 400000);
    if (datos.posiciones.length === 0) {
        mostrarError(contenedor, 'Este archivo no contiene movimientos G0/G1/G2/G3 reconocibles.');
        avisarListo2();
        return;
    }

    contenedor.innerHTML = '';
    const escena = new THREE.Scene();
    escena.background = new THREE.Color(fondo);
    const camara = new THREE.PerspectiveCamera(50, 1, 0.01, 5000);
    const renderer = new THREE.WebGLRenderer({ antialias: true });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    contenedor.appendChild(renderer.domElement);
    escena.add(new THREE.HemisphereLight(0xffffff, oscuro ? 0x3A4048 : 0x8A9098, 1.2));

    const geometria = new THREE.BufferGeometry();
    geometria.setAttribute('position', new THREE.BufferAttribute(datos.posiciones, 3));
    geometria.setAttribute('color', new THREE.BufferAttribute(datos.colores, 3));
    geometria.computeBoundingBox();
    const material = new THREE.LineBasicMaterial({ vertexColors: true });
    const lineas = new THREE.LineSegments(geometria, material);
    const caja = geometria.boundingBox;
    const centro = caja.getCenter(new THREE.Vector3());
    const tam = caja.getSize(new THREE.Vector3());
    lineas.position.sub(centro);
    escena.add(lineas);

    const radio = Math.max(tam.x, tam.y, tam.z, 1);
    camara.position.set(radio * 1.15, radio * 0.8, radio * 1.4);
    camara.near = radio / 100;
    camara.far = radio * 60;
    camara.updateProjectionMatrix();
    const orbita = new OrbitControls(camara, renderer.domElement);
    orbita.enableDamping = true;
    orbita.dampingFactor = 0.08;
    orbita.autoRotate = !!estado.autogiro && !window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    orbita.autoRotateSpeed = 1.0;
    orbita.addEventListener('start', () => { orbita.autoRotate = false; });
    orbita.target.set(0, 0, 0);
    orbita.update();

    const rejilla = new THREE.GridHelper(radio * 3.2, 16,
        oscuro ? 0x3B424A : 0xB9BEB4, oscuro ? 0x23282E : 0xDDE1D8);
    rejilla.position.y = caja.min.y - centro.y;
    escena.add(rejilla);
    const ejes = new THREE.AxesHelper(radio * 0.28);
    ejes.position.set(0, rejilla.position.y, 0);
    escena.add(ejes);

    const ajustar = () => {
        const w = contenedor.clientWidth || 800, h = contenedor.clientHeight || 600;
        renderer.setSize(w, h, false);
        camara.aspect = w / h;
        camara.updateProjectionMatrix();
    };
    const observador = new ResizeObserver(ajustar);
    observador.observe(contenedor);
    ajustar();

    let vivo = true;
    renderer.setAnimationLoop(() => {
        if (!vivo) return;
        orbita.update();
        renderer.render(escena, camara);
    });
    renderer.domElement.addEventListener('dblclick', () => {
        camara.position.set(radio * 1.15, radio * 0.8, radio * 1.4);
        orbita.target.set(0, 0, 0);
        orbita.update();
    });

    function duracion(seg) {
        if (!seg || seg <= 0) return '—';
        const h = Math.floor(seg / 3600), m = Math.floor((seg % 3600) / 60), s = seg % 60;
        return (h ? h + ' h ' : '') + (h || m ? m + ' min ' : '') + s + ' s';
    }
    const panel = document.createElement('div');
    panel.className = 'modelo-panel';
    const filas = [
        ['Capas', datos.capas.toLocaleString('es')],
        ['Tiempo estimado', duracion(datos.tiempoSeg)],
        ['Filamento', datos.filamento > 0 ? datos.filamento.toLocaleString('es') + ' mm' : '—'],
        ['Segmentos', datos.segmentos.toLocaleString('es')]
    ];
    if (datos.min && datos.max) {
        const fmt = v => v.toFixed(1);
        filas.push(['Coordenadas X', fmt(datos.min[0]) + ' … ' + fmt(datos.max[0]) + ' mm']);
        filas.push(['Coordenadas Y', fmt(datos.min[1]) + ' … ' + fmt(datos.max[1]) + ' mm']);
        filas.push(['Coordenadas Z', fmt(datos.min[2]) + ' … ' + fmt(datos.max[2]) + ' mm']);
    }
    panel.innerHTML = '<div class="modelo-panel-titulo">G-code · impresión 3D</div>' +
        filas.map(f => '<div class="modelo-panel-fila"><strong>' + escapar(f[0]) + '</strong><span>' + escapar(f[1]) + '</span></div>').join('');
    contenedor.appendChild(panel);
    const pista = document.createElement('div');
    pista.className = 'modelo-pista';
    pista.textContent = 'Arrastra para girar · rueda para acercar · doble clic reinicia · ejes X/Y/Z';
    contenedor.appendChild(pista);
    if (datos.recortado) {
        const aviso = document.createElement('div');
        aviso.className = 'modelo-error';
        aviso.textContent = 'Vista acotada: se muestran los primeros 16 MB o 400.000 segmentos del G-code.';
        contenedor.appendChild(aviso);
    }

    window.__parar3d = () => {
        if (!vivo) return;
        vivo = false;
        renderer.setAnimationLoop(null);
        observador.disconnect();
        orbita.dispose();
        geometria.dispose();
        material.dispose();
        try { renderer.dispose(); } catch { }
    };
    avisarListo2();
}

function mostrarError(contenedor, mensaje) {
    const e = document.createElement('div');
    e.className = 'modelo-error';
    e.innerHTML = '<b>No se pudo mostrar el G-code.</b><br>' + escapar(mensaje);
    contenedor.appendChild(e);
}

function avisarListo2() {
    try { window.chrome?.webview?.postMessage({ cmd: 'listo' }); } catch (e) { }
}
