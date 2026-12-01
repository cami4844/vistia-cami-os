# Vistia

**Vistia · Powered by Cami-OS** es un visor universal local para Windows, con una base Linux en desarrollo. Abre imágenes, video, audio, PDF, Office, HTML estático, código, Minecraft, comprimidos y modelos 3D, sin modificar los archivos originales.

> **Vistia 1.2.7 (2026-12-01):** separa `Vistia.Core`, `Vistia.Windows`, `Vistia.Linux` y la UI compartida. Añade 7Z/RAR/TAR/GZ/BZ2/XZ/ZST/LZ4, niveles honestos de compatibilidad, tema automático, seguridad de HTML y transformaciones de imagen. Consulta `FORMATOS_COMPATIBLES.md`, `INFORME_LINUX.md`, `INFORME_VISUAL.md` y `CASOS_VISTIA.md` (sección H).

## Descargar

La release actual es **Vistia 1.2.7**:

- Ejecutable: `Vistia.exe` para Windows x64.
- Requiere **.NET 10 Desktop Runtime x64** y **WebView2 Evergreen**.
- FFmpeg/ffprobe en `PATH` habilita remux y transcodificación. Los formatos directos siguen funcionando sin él.
- Magick.NET, WebView2Loader y Ghostscript portátil se incluyen con sus licencias correspondientes.

[Descargar instalador Vistia 1.2.7](https://github.com/cami4844/vistia-cami-os/releases/download/v1.2.7/Vistia-1.2.7-Setup.exe)

El instalador incluye la aplicación, crea accesos directos y descarga .NET Desktop Runtime o WebView2 solo si faltan. El ZIP queda disponible únicamente para uso técnico.

Para Linux x64 se publica `vistia-cami-os_1.2.7_amd64.deb`, autocontenido y con integración Nemo. Su instalación y compatibilidad por distribución deben validarse con `INFORME_LINUX.md`; no se generaliza el resultado a distribuciones no probadas.

## Uso rápido

1. Abre `Vistia.exe`; queda en la bandeja sin mostrar una ventana automática.
2. Selecciona un archivo y pulsa **Espacio**, **doble espacio** o **Espacio+V**.
3. **Ctrl+Espacio** recupera la última vista fuera de edición.
4. **Ctrl+F** fija/desfija; **Ctrl+I** muestra información; **Enter** abre con su aplicación.
5. Una vista sin fijar se cierra al cambiar de aplicación, con Espacio, Escape o X.

La nueva vista se presenta al frente aunque Vistia esté en segundo plano. Renombrar, buscar, formularios, editores e IME conservan la escritura.

## Bandeja

Menú Vistia redondeado con fondo tinta y selección terracota:

- Inicio y Abrir archivo.
- Mostrar última vista.
- Fijar/Desfijar vista.
- Pausar/Reanudar activación.
- Tema automático/claro/oscuro.
- Iniciar con Windows.
- Registro de diagnóstico.
- Reiniciar Vistia y Salir.

Reiniciar espera a que termine el proceso anterior y no duplica instancias.

## Reproductor

Controles propios de reproducción, progreso/búfer, miniaturas bajo demanda, volumen, velocidad, bucle, ajuste, pantalla completa y PiP condicional. La caché multimedia tiene un máximo de **5 GB** y no altera los originales.

Cada archivo usa identidad propia y las respuestas directas evitan caché. Las conversiones canceladas no se reutilizan. La barra continúa avanzando después de arrastrarla.

## Formatos

- **Imagen:** PNG, JPG, GIF, WebP, AVIF, HEIC/HEIF, JXL, PSD/PSB, AI, EPS, DNG/RAW compatibles, JP2, QOI, TGA, DDS, EXR, HDR, TIFF, SVG, BMP e ICO.
- **Video/audio:** MP4, MOV, WebM, MKV, AVI, WMV, FLV, MPEG/TS, 3GP, MP3, WAV, FLAC, OGG, M4A, AAC, OPUS, WMA y AIFF, entre otros reconocidos por FFmpeg.
- **Documentos:** PDF, DOCX/DOCM/DOTX, XLSX/XLSM/XLSB/CSV/TSV/ODS y PPTX/PPTM/PPSX/POTX.
- **Web/código:** HTML estático sin scripts/formularios/red, Código, Dividir, Markdown y más de 60 lenguajes.
- **Minecraft:** MCPACK, MCADDON, MCWORLD, MCTEMPLATE, JAR y skins 2D/3D. No se extraen ni ejecutan contenidos; no se promete render del terreno.
- **3D:** STL, OBJ, PLY, GLB, GLTF, FBX, 3DS, DAE y 3MF.
- **Comprimidos:** ZIP, 7Z, RAR, TAR, GZ, BZ2, XZ, ZST y LZ4, además de CBZ, EPUB, APK, JAR, WHL, VSIX y XPI. Lectura interna máxima de 64 MB y límites contra zip-slip/bombas.
- **Fuentes:** TTF, OTF, WOFF, WOFF2 y TTC.

## Privacidad

El visor usa el host virtual local `https://vistia.local`; no requiere internet ni cuentas. La configuración, caché y registro se guardan en las carpetas Vistia del perfil del usuario. Los paquetes de publicación no incluyen configuración, caché, registros ni archivos personales.

## Compilar

Requisito: SDK de .NET 10 con cargas WPF/WinForms para Windows. Linux usa Avalonia/NativeWebView y sus dependencias nativas descritas en `INFORME_LINUX.md`.

```powershell
dotnet publish Vistia.Windows.csproj -c Release -r win-x64 --self-contained false -o publish-windows
dotnet publish Vistia.Linux/Vistia.Linux.csproj -c Release -r linux-x64 --self-contained true -o publish-linux
```

Windows produce `publish-windows/Vistia.exe`; Linux produce el apphost `publish-linux/vistia`, ambos con `Assets`. El DEB se construye con `packaging/linux/construir-deb.sh` en Linux o `construir_deb.py` de forma multiplataforma.

## Verificación de la release 1.0.7 (registro histórico)

- Compilación Release: **0 errores y 0 advertencias**.
- Módulos propios JavaScript con sintaxis validada por `node --check`.
- Recursos publicados comparados con las fuentes: idénticos.
- Ejecutable: **4.101.914 bytes**, versión **1.0.7.0**.
- SHA-256 del ejecutable: `49B1B1D260A12BEF0A7BB9A1B3202D6E09A9628CD6A87462F53F89C7D0C412CB`.

Cami realiza la validación funcional. Las pruebas de aceptación están en `CASOS_VISTIA.md`.

## Verificación técnica de Vistia 1.2.7

- Windows Release: **0 errores y 0 advertencias**.
- Linux `linux-x64` Release: **0 errores y 0 advertencias**.
- `node --check Assets/app/vista.js`: correcto.
- DEB: estructura, rutas, contenido y permisos verificados.
- Instalador Windows compilado y verificado antes de publicar.
- La validación funcional/visual de esta versión corresponde a Cami; los casos pendientes están en `CASOS_VISTIA.md`.

Powered by **Cami-OS · cami4844**.
