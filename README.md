# Vistia

**Vistia · Powered by Cami-OS** es un visor universal local para Windows y con paquete Linux x64. Abre imágenes, video, audio, PDF, Office, HTML estático, código, Minecraft, comprimidos y modelos 3D sin modificar los archivos originales, salvo edición confirmada de texto plano, Markdown, código fuente o CSV.

> **Vistia 1.3.0 (2026-12-24):** Windows se publica autocontenido: el runtime .NET 10 x64 viaja con `Vistia.exe` y el Setup solo comprueba WebView2. Llega el rediseño Asfalto/Lienzo, el teclado completo del visor (←/→, Alt+←/→, búsqueda de código, zoom y F11), la navegación con historial y migas, la vista de skin de Minecraft y límites reales de lectura en documentos. Detalle en `RELEASE_NOTES.md` y casos en `CASOS_VISTIA.md`.

## Descargar

> **Vistia 1.3.1 (en preparación, paquetes locales):** pestañas «Vista previa» y «Original» en formatos visuales, edición confirmada solo de texto plano/Markdown/código/CSV, aviso de cambios sin guardar, navegación real por carpetas dentro de ZIP y extracción de copia editable sin reescribir el comprimido, metadatos de STL ASCII/binario, visor 3D de G-code, botón «Información» en todos los formatos, 42 iconos SVG independientes y barra responsiva que pasa de texto+iconos a iconos y finalmente a un menú **⋯**. Todas las capacidades de 1.3.0 se conservan.

La última release publicada es **Vistia 1.3.0**:

- **Windows recomendado:** `Vistia-1.3.0-Setup.exe`. Instalación por usuario, accesos directos y comprobación de WebView2 (solo lo descarga si falta).
- **Windows portable:** `Vistia-1.3.0-win-x64.zip`. Contiene la carpeta `Vistia-1.3.0-win-x64` con `Vistia.exe`, sus DLL nativas, `Assets\` y `LEEME_VISTIA.md`.
- **Linux x64:** `vistia-cami-os_1.3.0_amd64.deb`. Runtime .NET incluido e integración para Nemo; usa WebKitGTK, FFmpeg y Ghostscript del sistema. La compilación y el paquete se generan, pero la ejecución real en Linux queda pendiente de validación en un equipo Linux.
- **Hashes:** `SHA256SUMS.txt`.

[Descargar instalador Vistia 1.3.0](https://github.com/cami4844/vistia-cami-os/releases/download/v1.3.0/Vistia-1.3.0-Setup.exe)

En Windows no hace falta instalar .NET. Sí se requiere **Microsoft Edge WebView2 Runtime** (incluido en Windows 11; en Windows 10 puede faltar y el Setup lo descarga). FFmpeg/ffprobe en `PATH` habilita remux y transcodificación; los formatos directos siguen funcionando sin él. Magick.NET, WebView2Loader, Ghostscript portátil y DOMPurify van incluidos con sus licencias.

## Uso rápido

1. Abre `Vistia.exe`; queda en la bandeja sin mostrar una ventana automática.
2. Selecciona un archivo y pulsa **Espacio**, **doble Espacio** o **Espacio+V**.
3. **Ctrl+Espacio** recupera la última vista fuera de edición.
4. **Ctrl+F** fija/desfija la vista; **Ctrl+I** muestra información; **Enter** abre con la aplicación predeterminada.
5. Una vista sin fijar se cierra al cambiar de aplicación, con Espacio, Escape o la X.

La vista nueva se presenta al frente aunque Vistia esté en segundo plano. Renombrar, buscar, formularios, editores e IME conservan la escritura. **Espacio+V** solo abre la selección desde el Explorador o un diálogo de archivos; dentro de una vista propia no hace nada y en otros contextos se ignora.

## Teclado del visor

- **← / →:** archivo anterior y siguiente en la carpeta o dentro del ZIP interno. En el reproductor, las flechas buscan sin cambiar de archivo.
- **Alt + ← / →:** atrás y adelante en el historial. También responden los botones laterales del ratón.
- **Botones del visor y migas:** atrás, adelante, subir de carpeta, volver a la carpeta de origen o al ZIP interno.
- **Ctrl+F:** en código abre la búsqueda con contador de coincidencias, resaltado de línea, **Enter** para la siguiente, **Escape** para salir del campo y opciones **Ajustar líneas** y **Copiar**. En el resto de vistas fija o desfija.
- **Ctrl+I:** información del archivo y nivel de compatibilidad.
- **Ctrl + + / − / 0:** acercar, alejar y restablecer zoom.
- **F11:** pantalla completa.
- **Escape:** cierra la vista cuando no hay un campo de texto o control interactivo activo.

## Bandeja

Menú Vistia en Asfalto oscuro:

- Ventana de inicio y Abrir archivo.
- Mostrar última vista.
- Fijar/Desfijar vista.
- Pausar/Reanudar activación.
- Tema: Automático, Claro u Oscuro.
- Iniciar con Windows.
- Abrir registro de diagnóstico.
- Reiniciar Vistia y Salir.

Reiniciar espera a que termine el proceso anterior y no duplica instancias.

## Reproductor

Controles propios de reproducción, progreso/búfer, miniaturas bajo demanda, volumen, velocidad, bucle, ajuste, pantalla completa y PiP condicional. La caché multimedia tiene un máximo de **5 GB** y no altera los originales.

Cada archivo usa identidad propia y las respuestas directas evitan caché. Las conversiones canceladas no se reutilizan. La barra continúa avanzando después de arrastrarla.

## Formatos

- **Imagen:** PNG, JPG, GIF, WebP, AVIF, HEIC/HEIF, JXL, PSD/PSB, AI, EPS, DNG/RAW compatibles, JP2, QOI, TGA, DDS, EXR, HDR, TIFF, SVG, BMP e ICO. Rotación ±90°, reflejo horizontal/vertical y restauración sin tocar el original.
- **Video/audio:** MP4, MOV, WebM, MKV, AVI, WMV, FLV, MPEG/TS, 3GP, MP3, WAV, FLAC, OGG, M4A, AAC, OPUS, WMA y AIFF, entre otros reconocidos por FFmpeg.
- **Documentos:** PDF, DOCX/DOCM/DOTX, XLSX/XLSM/XLSB/CSV/TSV/ODS y PPTX/PPTM/PPSX/POTX. La lectura de texto de DOCX y PPTX tiene topes reales de bytes (2 MB por lámina y 8 MB por documento) sin confiar en el tamaño declarado dentro del ZIP.
- **Web/código:** HTML estático sin scripts, formularios ni red; Código con búsqueda; Dividir; Markdown con columna de lectura y saneado local con DOMPurify 3.2.6.
- **Minecraft:** MCPACK, MCADDON, MCWORLD, MCTEMPLATE, JAR y skins 2D/3D. La skin 64×64 tiene visor propio: Plano, Caminar, Girar, Segunda capa y modelo Slim/Classic. No se extraen ni ejecutan contenidos; no se promete render del terreno.
- **3D:** STL, OBJ, PLY, GLB, GLTF, FBX, 3DS, DAE y 3MF.
- **Comprimidos:** ZIP, 7Z, RAR, TAR, GZ, BZ2, XZ, ZST y LZ4, además de CBZ, EPUB, APK, JAR, WHL, VSIX y XPI. Lectura interna máxima de 64 MB y límites contra zip-slip y bombas.
- **Fuentes:** TTF, OTF, WOFF, WOFF2 y TTC.
- **SQLite:** lectura en modo ReadOnly/query_only.

El catálogo completo con niveles de compatibilidad está en `FORMATOS_COMPATIBLES.md`.

## Privacidad

El visor usa el host virtual local `https://vistia.local`; no requiere internet ni cuentas. La configuración, la caché y el registro se guardan en las carpetas Vistia del perfil del usuario. Los paquetes de publicación no incluyen configuración, caché, registros ni archivos personales. Los enlaces externos de Markdown o HTML solo se abren con una acción explícita en el navegador del sistema.

## Compilar

Requisito: SDK de .NET 10 con cargas WPF/WinForms para Windows. Linux usa Avalonia/NativeWebView y sus dependencias nativas descritas en `INFORME_LINUX.md`. El Setup necesita Inno Setup 6.7.4 y el DEB requiere Python 3 (solo biblioteca estándar).

```powershell
dotnet publish Vistia.Windows.csproj -c Release -r win-x64 --self-contained true -o publish\1.3.0\Windows
dotnet publish Vistia.Linux\Vistia.Linux.csproj -c Release -r linux-x64 --self-contained true -o publish\1.3.0\Linux
ISCC.exe installer\Vistia.iss
python packaging\linux\construir_deb.py publish\1.3.0\Linux packaging\linux publish\1.3.0\vistia-cami-os_1.3.0_amd64.deb
```

Windows produce `Vistia.exe` junto a DLL nativas, `runtimes\` y `Assets\`; Linux produce el apphost `vistia` con `Assets`. El ZIP portable se crea desde la carpeta `publish\1.3.0\Windows` añadiendo `LEEME_VISTIA.md`.

## Verificación técnica de Vistia 1.3.0

- Windows Release: **0 errores y 0 advertencias**. `Vistia.exe` con versión de archivo **1.3.0.0**, producto Vistia y compañía Cami-OS.
- Linux `linux-x64` Release y publish: **0 errores y 0 advertencias**.
- Módulos JavaScript propios de `Assets/app`: sintaxis validada con `node --check`, **0 fallos**.
- CSP de `viewer.html`: el hash SHA-256 del importmap coincide con el declarado y no se añadió `unsafe-inline` a los scripts.
- Auditoría CSS: 0 usos de `ease-in`, `transition: all`, `Bahnschrift`, `text-transform: uppercase` o `capitalize`; sombras con alfa máximo 0.12; ningún texto XAML por debajo de 12 px.
- Contraste: todos los tokens CSS de ambos temas alcanzan **4.5:1 o más**; los colores nuevos de texto y foco en WPF superan 5.2:1 en claro y 7.3:1 en oscuro. Prueba de humo WPF de `VistaInicio` y `VentanaInfo` en claro y oscuro: correcta.
- QA técnico local del visor (DOM, CDP, UIAutomation y registro, sin capturas en esta ronda): ←/→ y Alt+←/→ con historial real, botones laterales, migas, volver a carpeta y a ZIP interno, búsqueda de código con 2 coincidencias y línea resaltada, Ajustar líneas, Copiar, Ctrl+I, zoom, F11, imagen nativa, audio con búsqueda y reproducción, skin de Minecraft y columna Markdown en claro, oscuro y ventana de 560 px sin desbordamiento horizontal.
- Paquetes generados: Setup, ZIP portable y DEB. El ZIP se validó abriendo su índice (636 entradas bajo `Vistia-1.3.0-win-x64/`, con la licencia de DOMPurify y `LEEME_VISTIA.md`). El DEB se verificó en estructura, contenido y permisos.
- El ZIP portable se extrajo en una carpeta limpia y se ejecutó `Vistia.exe --preview` desde ella: cargó `a_uno.md` con `purify.min.js`, `arranque.js` y `vista.js` locales; ←/→ y Alt+←/→ recorrieron archivos e historial con los botones de navegación actualizados; Ctrl+I abrió «Información · Vistia»; sin errores en el registro.
- El Setup no se instaló sobre el equipo de trabajo para no tocar la versión 1.2.7 instalada; la instalación limpia y la valoración visual con capturas quedan pendientes de Cami.

Hashes y tamaños en `SHA256SUMS.txt`. Registro histórico de 1.2.7: Windows y Linux Release con 0 errores y 0 advertencias; `vista.js` válido con `node --check`; DEB con estructura, rutas, contenido y permisos verificados; Setup compilado.

Powered by **Cami-OS · cami4844**.
