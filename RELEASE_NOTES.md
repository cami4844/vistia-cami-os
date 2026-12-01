# Vistia 1.2.7

**Vistia · Powered by Cami-OS** — visor universal local para Windows y primer paquete Linux x64.

## Descargas

- **Windows recomendado:** `Vistia-1.2.7-Setup.exe`. Instalación por usuario, accesos directos y descarga de .NET 10 Desktop Runtime/WebView2 solo si faltan.
- **Windows portable:** `Vistia-1.2.7-win-x64.zip`.
- **Linux x64:** `vistia-cami-os_1.2.7_amd64.deb`, autocontenido, con WebKitGTK, FFmpeg y Ghostscript como dependencias del sistema.
- **Hashes:** `SHASUMS256.txt`.

## Novedades

### Multiplataforma

- Nuevo núcleo `Vistia.Core` compartido por Windows y Linux.
- Nueva aplicación Linux con Avalonia 12.2.1 y NativeWebView 12.1.2.
- Servidor local limitado a 127.0.0.1, instancia única por socket Unix y apertura múltiple.
- Integración para Nemo; plantillas para Nautilus, Dolphin y Thunar.
- Windows conserva Espacio, doble espacio, Espacio+V, Ctrl+Espacio, Shell/UIA, bandeja y WebView2.

### Formatos

- Detección modular por extensión y firma binaria, con niveles honestos de compatibilidad.
- AVIF, HEIC/HEIF, CR3, audio MP4 y QuickTime diferenciados dentro de contenedores `ftyp`.
- Firmas JXL, imágenes, fuentes, contenedores, SQLite, 3D y binarios ampliadas.
- Nuevos contenedores 7Z, RAR, TAR, GZ, BZ2, XZ, ZST y LZ4 mediante SharpCompress 1.0.0.
- Catálogo completo en `FORMATOS_COMPATIBLES.md`.

### Seguridad

- Lectura interna sin extraer a disco: máximo 64 MB por entrada y ratio de descompresión máximo 200:1.
- Bloqueo de rutas absolutas, unidades Windows, segmentos `..` y otras entradas inseguras.
- Límite de 1.500 filas visibles y 10.000 entradas examinadas, con recorte declarado.
- HTML local estático: JavaScript, formularios y red desactivados mediante sandbox y CSP.
- Enlaces externos solo mediante una acción explícita.
- SQLite continúa en ReadOnly/query_only; los originales no se modifican.

### Interfaz

- Identidad papel/tinta/terracota con acento `#FFC93C` y secundario `#2B241C`.
- Botones con hover, presionado, deshabilitado y foco; menús agrupados y animaciones con reducción de movimiento.
- Rotación ±90°, reflejo horizontal/vertical y restauración de imágenes sin tocar el original.
- Tema automático/claro/oscuro e insignia visible del nivel de compatibilidad.

## Correcciones

- PLY usa correctamente índices base cero y tamaños reales de propiedades.
- OBJ resuelve índices negativos relativos.
- STL/OBJ/PLY tienen límites de tamaño y triángulos para evitar reservas excesivas.
- Windows y Linux comparten el mismo generador de estado, evitando comportamientos divergentes.
- Las imágenes nativas Linux usan el visor web compartido.
- La navegación Linux utiliza el origen loopback real para CSP, recursos y mensajes.
- El empaquetador DEB fija permisos Unix correctos incluso al construir desde Windows.

## Verificación técnica

- Windows Release: 0 errores y 0 advertencias.
- Linux linux-x64 Release: 0 errores y 0 advertencias.
- JavaScript propio validado con `node --check`.
- DEB verificado: estructura ar/control/data, rutas, contenido, enlaces y permisos.
- Instalador Windows compilado y paquete instalado localmente antes de publicar.
- Textos de licencias y avisos de terceros incluidos; inventario en `DEPENDENCIAS_Y_LICENCIAS.md`.

## Límites conocidos

- La primera instalación Linux y la compatibilidad con cada distribución/WebKit requieren validación real; no se afirma soporte probado para todas ellas.
- La validación funcional/visual de los nuevos casos H01–H38 corresponde a Cami y no se sustituye por compilación o empaquetado.
- HTML se muestra deliberadamente estático; los scripts del documento no se ejecutan.
- Algunos formatos dependen de códecs, delegados o recursos externos y se presentan como parciales, metadatos o apertura externa.

**Full Changelog**: https://github.com/cami4844/vistia-cami-os/compare/v1.0.7...v1.2.7
