let promesaSkinview3d;

function cargarSkinview3d() {
    if (window.skinview3d?.SkinViewer) return Promise.resolve();
    if (!promesaSkinview3d) {
        promesaSkinview3d = new Promise((resolve, reject) => {
            const script = document.createElement('script');
            script.src = '/js/skinview3d/skinview3d.bundle.js';
            script.onload = () => window.skinview3d?.SkinViewer ? resolve() : reject(new Error('Skinview3d no quedó disponible'));
            script.onerror = () => reject(new Error('No se pudo cargar Skinview3d local'));
            document.head.appendChild(script);
        }).catch(error => { promesaSkinview3d = null; throw error; });
    }
    return promesaSkinview3d;
}

export async function initSkin(estado, pantalla, esActual = () => true) {
    await cargarSkinview3d();
    if (!esActual()) return;
    if (window.__parar3d) window.__parar3d();
    pantalla.innerHTML = '';
    const raiz = document.createElement('section');
    raiz.className = 'skin-visor';
    raiz.innerHTML = `
        <div class="skin-controles">
            <button type="button" data-a="plano">Plano</button>
            <button type="button" data-a="caminar" class="activo">Caminar</button>
            <button type="button" data-a="girar">Girar</button>
            <button type="button" data-a="capas" class="activo">Segunda capa</button>
            <button type="button" data-a="modelo">Modelo</button>
        </div>
        <div class="skin-lienzo"><span class="skin-estado">Cargando skin…</span></div>`;
    pantalla.appendChild(raiz);
    const lienzo = raiz.querySelector('.skin-lienzo');
    const textoEstado = raiz.querySelector('.skin-estado');
    const url = origenArchivo(estado);
    const canvas = document.createElement('canvas');
    canvas.className = 'skin-3d';
    canvas.setAttribute('aria-label', 'Modelo 3D de ' + (estado.nombre || 'skin Minecraft'));
    lienzo.appendChild(canvas);

    const visor = new window.skinview3d.SkinViewer({
        canvas,
        width: Math.max(320, lienzo.clientWidth || 640),
        height: Math.max(260, lienzo.clientHeight || 480),
        background: estado.tema === 'oscuro' ? 0x0D0E0F : 0xF3F4F1,
        enableControls: true,
        fov: 45,
        zoom: 0.82
    });
    try {
        await visor.loadSkin(url, { model: 'auto-detect' });
    } catch (error) {
        try { visor.dispose(); } catch { }
        raiz.remove();
        throw new Error('No se pudo leer la skin como textura Minecraft: ' + (error?.message || error));
    }
    if (!esActual()) {
        visor.dispose();
        raiz.remove();
        return;
    }

    const plano = document.createElement('img');
    plano.className = 'skin-plano';
    plano.src = visor.skinCanvas.toDataURL('image/png');
    plano.alt = 'Textura plana de ' + (estado.nombre || 'skin Minecraft');
    plano.hidden = true;
    lienzo.appendChild(plano);

    const entorno = {
        caminar: true,
        girar: estado.autogiro !== false,
        capas: true,
        abortos: new AbortController(),
        detenido: false
    };
    visor.globalLight.intensity = 1.8;
    visor.cameraLight.intensity = 0.85;
    visor.autoRotate = entorno.girar;
    visor.autoRotateSpeed = 1.0;
    visor.animation = new window.skinview3d.WalkingAnimation();
    visor.animation.speed = 1.15;
    visor.playerObject.skin.setOuterLayerVisible(true);
    textoEstado.textContent = 'Skinview3d · arrastra para orbitar · rueda para acercar';

    const botonGirar = raiz.querySelector('[data-a="girar"]');
    const botonModelo = raiz.querySelector('[data-a="modelo"]');
    botonGirar.classList.toggle('activo', entorno.girar);
    function actualizarModelo() {
        const slim = visor.playerObject.skin.modelType === 'slim';
        botonModelo.textContent = slim ? 'Classic' : 'Slim';
        botonModelo.title = slim ? 'Modelo Slim activo; cambiar a Classic' : 'Modelo Classic activo; cambiar a Slim';
    }
    actualizarModelo();

    const redimensionar = () => {
        if (entorno.detenido) return;
        visor.setSize(Math.max(320, lienzo.clientWidth || 640), Math.max(240, lienzo.clientHeight || 480));
    };
    const observador = new ResizeObserver(redimensionar);
    observador.observe(lienzo);
    redimensionar();

    raiz.querySelector('[data-a="plano"]').addEventListener('click', ev => {
        const mostrarPlano = canvas.style.display !== 'none';
        canvas.style.display = mostrarPlano ? 'none' : 'block';
        plano.hidden = !mostrarPlano;
        visor.renderPaused = mostrarPlano;
        ev.currentTarget.classList.toggle('activo', mostrarPlano);
        textoEstado.textContent = mostrarPlano ? 'Vista plana de la textura' : 'Skinview3d · arrastra para orbitar · rueda para acercar';
    }, { signal: entorno.abortos.signal });

    raiz.querySelector('[data-a="caminar"]').addEventListener('click', ev => {
        entorno.caminar = !entorno.caminar;
        visor.animation = entorno.caminar ? new window.skinview3d.WalkingAnimation() : null;
        if (visor.animation) visor.animation.speed = 1.15;
        ev.currentTarget.classList.toggle('activo', entorno.caminar);
    }, { signal: entorno.abortos.signal });

    botonGirar.addEventListener('click', () => {
        entorno.girar = !entorno.girar;
        visor.autoRotate = entorno.girar;
        botonGirar.classList.toggle('activo', entorno.girar);
    }, { signal: entorno.abortos.signal });

    raiz.querySelector('[data-a="capas"]').addEventListener('click', ev => {
        entorno.capas = !entorno.capas;
        visor.playerObject.skin.setOuterLayerVisible(entorno.capas);
        ev.currentTarget.classList.toggle('activo', entorno.capas);
    }, { signal: entorno.abortos.signal });

    botonModelo.addEventListener('click', async () => {
        const nuevo = visor.playerObject.skin.modelType === 'slim' ? 'default' : 'slim';
        botonModelo.disabled = true;
        try {
            await visor.loadSkin(url, { model: nuevo });
            if (entorno.detenido) return;
            visor.playerObject.skin.setOuterLayerVisible(entorno.capas);
            actualizarModelo();
        } catch (error) {
            textoEstado.textContent = 'No se pudo cambiar el modelo: ' + (error?.message || error);
        } finally {
            botonModelo.disabled = false;
        }
    }, { signal: entorno.abortos.signal });

    window.__parar3d = () => {
        if (entorno.detenido) return;
        entorno.detenido = true;
        entorno.abortos.abort();
        observador.disconnect();
        visor.renderPaused = true;
        try { visor.dispose(); } catch { }
        canvas.remove();
        raiz.remove();
    };
}

function origenArchivo(estado) {
    let base = estado.src || (estado.zipi != null
        ? '/zipfile/' + estado.zipi + '/' + encodeURIComponent(estado.ext || 'png')
        : '/file/' + encodeURIComponent(estado.ext || 'png'));
    const id = estado.archivoId || '';
    if (id && !base.includes('?')) base += '?id=' + encodeURIComponent(id);
    const url = new URL(base, window.location.origin);
    const local = url.origin === window.location.origin || url.hostname === 'vistia.local';
    if (!local || (url.protocol !== 'https:' && url.protocol !== 'http:')) throw new Error('Solo se permiten skins locales de Vistia');
    return url.href;
}
