// Tintero Vista - visor 3D con three.js (glb gltf obj stl ply fbx 3ds dae 3mf)
import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { DRACOLoader } from 'three/addons/loaders/DRACOLoader.js';
import { OBJLoader } from 'three/addons/loaders/OBJLoader.js';
import { STLLoader } from 'three/addons/loaders/STLLoader.js';
import { PLYLoader } from 'three/addons/loaders/PLYLoader.js';
import { FBXLoader } from 'three/addons/loaders/FBXLoader.js';
import { ColladaLoader } from 'three/addons/loaders/ColladaLoader.js';
import { TDSLoader } from 'three/addons/loaders/TDSLoader.js';
import { ThreeMFLoader } from 'three/addons/loaders/3MFLoader.js';
import { MeshoptDecoder } from 'three/addons/libs/meshopt_decoder.module.js';

function escapar(s) {
    return String(s).replace(/[&<>"']/g, c => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[c]));
}

export async function initModelo(estado, contenedor, esActual = () => true) {
    if (!esActual()) return;
    const oscuro = estado.tema === 'oscuro';
    // Paleta Asfalto / Lienzo
    const fondo = oscuro ? 0x0D0E0F : 0xF3F4F1;

    const escena = new THREE.Scene();
    escena.background = new THREE.Color(fondo);

    const camara = new THREE.PerspectiveCamera(50, 1, 0.01, 5000);
    const renderer = new THREE.WebGLRenderer({ antialias: true });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    contenedor.appendChild(renderer.domElement);

    // Luces neutras de estudio: el modelo conserva su color real.
    escena.add(new THREE.HemisphereLight(0xffffff, oscuro ? 0x3A4048 : 0x8A9098, oscuro ? 1.05 : 1.3));
    const sol = new THREE.DirectionalLight(0xffffff, oscuro ? 1.7 : 2.0);
    sol.position.set(3, 6, 4);
    escena.add(sol);
    const relleno = new THREE.DirectionalLight(0xfff1d6, 0.65);
    relleno.position.set(-4, 2, -3);
    escena.add(relleno);

    const progreso = document.createElement('div');
    progreso.className = 'modelo-progreso';
    progreso.textContent = 'Cargando…';
    contenedor.appendChild(progreso);

    const orbita = new OrbitControls(camara, renderer.domElement);
    orbita.enableDamping = true;
    orbita.dampingFactor = 0.08;
    orbita.autoRotate = !!estado.autogiro && !window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    orbita.autoRotateSpeed = 1.1;
    orbita.addEventListener('start', () => { orbita.autoRotate = false; });

    // Identidad del archivo: evita que WebView2 reutilice el modelo anterior.
    const id = estado.archivoId ? '?id=' + encodeURIComponent(estado.archivoId) : '';
    const url = (estado.zipi != null
        ? '/zipfile/' + estado.zipi + '/' + encodeURIComponent(estado.ext || '')
        : '/file/' + encodeURIComponent(estado.ext || '')) + id;
    const ext = (estado.ext || '').toLowerCase();
    const alProgresar = ev => { if (ev.total) progreso.textContent = 'Cargando ' + Math.round(ev.loaded / ev.total * 100) + '%'; };

    let objeto = null;
    try {
        if (ext === 'glb' || ext === 'gltf' || estado.glb) {
            const loader = new GLTFLoader();
            const draco = new DRACOLoader();
            draco.setDecoderPath('/js/three/examples/jsm/libs/draco/gltf/');
            loader.setDRACOLoader(draco);
            loader.setMeshoptDecoder(MeshoptDecoder);
            const gltf = await loader.loadAsync(url, alProgresar);
            if (!esActual()) { renderer.dispose(); return; }
            objeto = gltf.scene;
            if (gltf.animations && gltf.animations.length) {
                const mezclador = new THREE.AnimationMixer(objeto);
                mezclador.clipAction(gltf.animations[0]).play();
                window.__anim3d = mezclador;
            }
        } else if (ext === 'obj') {
            objeto = await new OBJLoader().loadAsync(url, alProgresar);
            if (!esActual()) { renderer.dispose(); return; }
        } else if (ext === 'fbx') {
            objeto = await new FBXLoader().loadAsync(url, alProgresar);
            if (!esActual()) { renderer.dispose(); return; }
        } else if (ext === '3ds') {
            objeto = await new TDSLoader().loadAsync(url, alProgresar);
            if (!esActual()) { renderer.dispose(); return; }
        } else if (ext === 'dae') {
            const dae = await new ColladaLoader().loadAsync(url, alProgresar);
            if (!esActual()) { renderer.dispose(); return; }
            objeto = dae.scene;
        } else if (ext === '3mf') {
            objeto = await new ThreeMFLoader().loadAsync(url, alProgresar);
            if (!esActual()) { renderer.dispose(); return; }
        } else if (ext === 'stl' || ext === 'ply') {
            const geo = ext === 'stl'
                ? await new STLLoader().loadAsync(url, alProgresar)
                : await new PLYLoader().loadAsync(url, alProgresar);
            if (!esActual()) { renderer.dispose(); return; }
            geo.computeVertexNormals();
            const mat = new THREE.MeshStandardMaterial({
                color: 0xB9C0C8, roughness: 0.55, metalness: 0.08,
                vertexColors: !!geo.attributes.color, side: THREE.DoubleSide
            });
            objeto = new THREE.Mesh(geo, mat);
        } else {
            throw new Error('formato sin visor: ' + ext);
        }
    } catch (err) {
        progreso.remove();
        renderer.dispose();
        renderer.domElement.remove();
        const e = document.createElement('div');
        e.className = 'modelo-error';
        e.innerHTML = '<b>No se pudo cargar el modelo.</b><br>' + escapar((err && err.message) || err) +
            '<br><br><span class="modelo-nota">Si es .gltf con texturas externas, descárgalo como .glb</span>';
        contenedor.appendChild(e);
        avisarListo2();
        return;
    }
    progreso.remove();
    if (!esActual()) { renderer.dispose(); renderer.domElement.remove(); return; }

    // enmarcar: centrar y ajustar cámara
    const caja = new THREE.Box3().setFromObject(objeto);
    const centro = caja.getCenter(new THREE.Vector3());
    const tam = caja.getSize(new THREE.Vector3());
    const radio = Math.max(tam.x, tam.y, tam.z, 0.001);
    objeto.position.sub(centro);
    escena.add(objeto);

    camara.position.set(radio * 1.15, radio * 0.75, radio * 1.45);
    camara.near = radio / 100;
    camara.far = radio * 60;
    camara.updateProjectionMatrix();
    orbita.target.set(0, 0, 0);
    orbita.update();

    // Rejilla técnica sutil al piso
    const rejilla = new THREE.GridHelper(radio * 3.2, 16,
        oscuro ? 0x3B424A : 0xB9BEB4, oscuro ? 0x23282E : 0xDDE1D8);
    rejilla.position.y = caja.min.y - centro.y;
    escena.add(rejilla);
    const ejes = new THREE.AxesHelper(radio * 0.28);
    ejes.position.set(0, rejilla.position.y, 0);
    escena.add(ejes);

    // tamaño y bucle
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
        if (window.__anim3d) window.__anim3d.update(0.016);
        orbita.update();
        renderer.render(escena, camara);
    });
    window.__parar3d = () => {
        if (!vivo) return;
        vivo = false;
        renderer.setAnimationLoop(null);
        observador.disconnect();
        orbita.dispose();
        try { renderer.dispose(); } catch { }
        window.__anim3d = null;
    };

    renderer.domElement.addEventListener('dblclick', () => {
        camara.position.set(radio * 1.15, radio * 0.75, radio * 1.45);
        orbita.target.set(0, 0, 0);
        orbita.update();
    });

    const fm = n => n.toFixed(1);
    const panel = document.createElement('div');
    panel.className = 'modelo-panel';
    const meta = estado.meta3d || {};
    const filas = [
        ['Formato', meta.formato || (ext.toUpperCase() + (estado.glb ? ' → GLB' : ''))],
        ['Coordenadas X', fm(caja.min.x) + ' … ' + fm(caja.max.x)],
        ['Coordenadas Y', fm(caja.min.y) + ' … ' + fm(caja.max.y)],
        ['Coordenadas Z', fm(caja.min.z) + ' … ' + fm(caja.max.z)]
    ];
    if (meta.triangulos != null) filas.push(['Triángulos', meta.triangulos.toLocaleString('es')]);
    if (meta.unidades) filas.push(['Unidades', meta.unidades]);
    panel.innerHTML = '<div class="modelo-panel-titulo">Modelo 3D · coordenadas</div>' +
        filas.map(f => '<div class="modelo-panel-fila"><strong>' + escapar(f[0]) + '</strong><span>' + escapar(f[1]) + '</span></div>').join('');
    contenedor.appendChild(panel);
    const pista = document.createElement('div');
    pista.className = 'modelo-pista';
    pista.textContent = 'Arrastra para girar · rueda para acercar · doble clic reinicia · ejes X/Y/Z';
    contenedor.appendChild(pista);

    avisarListo2();
}

function avisarListo2() {
    try { window.chrome?.webview?.postMessage({ cmd: 'listo' }); } catch (e) { }
}
