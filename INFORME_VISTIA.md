# INFORME_VISTIA.md

**Vistia · Powered by Cami-OS**  
Fecha de auditoría: 2026-12-01  
Rama de trabajo: `evolucion/multiplataforma`  
Base: 1.0.7 (`2d9c7c5` + ocho archivos de correcciones ya existentes en el árbol de trabajo)

## 1. Estado y alcance

ETAPA 1 completada mediante lectura directa del código, recursos, documentación e instalador. No se ejecutaron pruebas funcionales o visuales: Cami realiza esas pruebas. La base heredada sí compiló en Release con **0 errores y 0 advertencias**.

La release 1.0.7 y su rama estable no fueron modificadas. Este documento distingue implementación existente, investigación documental y trabajo pendiente.

## 2. Arquitectura original

```text
Vistia.exe (net10.0-windows / win-x64)
├─ WPF + WinForms
│  ├─ PreviewWindow / VistaInicio / VentanaInfo
│  └─ bandeja y menú nativo
├─ Activación e integración Windows
│  ├─ WH_KEYBOARD_LL
│  ├─ COM Shell.Application
│  └─ UI Automation
├─ WebView2 (https://vistia.local)
│  ├─ ServidorAssets: recursos, archivos, Range, JSON y cachés
│  └─ HTML/CSS/JS de los visores
└─ Núcleo parcialmente independiente
   ├─ detección de extensiones y algunas firmas
   ├─ Magick.NET / FFmpeg / ffprobe
   ├─ SQLite ReadOnly + query_only
   ├─ parsers STL/OBJ/PLY y NBT Bedrock
   └─ System.IO.Compression para ZIP
```

El host virtual no necesita internet. WebView2 recibe el estado como JSON y los archivos se sirven por rutas locales con identidad para evitar contenido obsoleto. La aplicación conserva bandeja, instancia única y reintentos de inicialización.

## 3. Inventario técnico por clasificación

| Módulo | Multiplataforma actual | Exclusivo Windows | Pendiente de adaptación | Biblioteca externa / límite |
|---|---|---|---|---|
| `Config.cs` | JSON, BCL y carpetas especiales | — | política XDG y opciones nuevas | `System.Text.Json` |
| `PreviewRouter.cs` | extensiones, texto y firmas | — | catálogo modular y más firmas | no depende de SO |
| `RangoHttp.cs` | parser de una cabecera Range | — | conservar | BCL |
| `SqliteReader.cs` | lectura y paginación | — | diagnóstico de errores | Microsoft.Data.Sqlite; firma, ReadOnly y `query_only` |
| `ConversionMedia.cs` | procesos FFmpeg, caché y cancelación | llamada a registro Windows | separar registro y resolver ejecutable | FFmpeg/ffprobe externos |
| `MediaMiniaturas.cs` | FFmpeg y caché | `System.Drawing.Bitmap` para altura | reemplazar medición y endurecer cancelación | FFmpeg |
| `ImagenesAvanzadas.cs` | Magick.NET y caché | Ghostscript portátil Windows | backend Ghostscript por SO y límites | Magick.NET; delegados variables |
| `InformacionArchivo.cs` | archivos, imágenes, texto, ZIP, ffprobe | — | separar contratos de metadatos | Magick.NET / ffprobe |
| `Convertidor3d.cs` | parsers y GLB en memoria | — | corregir PLY, OBJ negativo y límites | parser propio |
| `Minecraft/*.cs` | ZIP, JSON, TOML básico y NBT Bedrock LE | — | Java NBT/MCA/schematics/mrpack | parser propio + ZIP |
| `ServidorAssets.cs` | JSON, archivos y Range parcialmente reutilizables | WebView2 y miniaturas WPF | separar servicio de contenido del adaptador WebView2 | WebView2 / WPF |
| `EntradaTeclado.cs` | — | user32, imm32 y UIA | mantener en `Vistia.Windows` | Windows |
| `KeyboardHook.cs` | — | WH_KEYBOARD_LL | mantener en `Vistia.Windows` | Windows |
| `ShellSelection.cs` | — | COM Shell y UIA | mantener en `Vistia.Windows` | Windows |
| `MenuVistia.cs` | — | WinForms y GDI+ | mantener; modernización visual aparte | Windows |
| `VistaController.cs` | navegación conceptual | WPF, Win32 y ventana concreta | extraer contratos sin alterar activación | Windows en la práctica |
| `PreviewWindow*` | — | WPF/WebView2/Win32 | conservar comportamiento 1.0.7 | Windows |
| `VistaInicio`, `VentanaInfo` | — | WPF | rediseño visual y configuración | Windows |
| `Assets/app`, `Assets/css`, `viewer.html` | HTML/CSS/JS compartible | canal `chrome.webview` | añadir adaptador NativeWebView | Web estándar |
| Three.js y visores JS | motor web compartible | canal host actual | recursos locales y límites comunes | bibliotecas incluidas |
| `installer/Vistia.iss` | — | Inno Setup y registro Windows | mantener instalador | Windows |

## 4. Funciones y formatos realmente implementados

| Área | Implementación comprobada en código | Límite real |
|---|---|---|
| Imágenes | WPF para formatos comunes; navegador para GIF/WebP/SVG/AVIF; Magick.NET para HEIC/JXL/RAW/PSB/AI/EPS/JP2/QOI/TGA/DDS/EXR/HDR/XBM/XPM; ag-psd para PSD | soporte depende del decodificador y delegados; no hay prueba por formato en esta auditoría |
| Multimedia | audio/video HTML, conversión/remux con FFmpeg, progreso, búfer, volumen, velocidad, bucle, PiP, fullscreen y sprites | códecs dependen del navegador/FFmpeg; no se validó reproducción |
| PDF | iframe del motor WebView2 | depende del visor del navegador |
| Office | docx-preview, SheetJS y pptx-preview; parsers C# de texto inmediato para DOCX/PPTX | vista de texto no equivale a render completo; DOC/XLS/PPT antiguos no tienen visor propio |
| Código | carga máxima 4 MB, hasta 12.000 líneas, búsqueda, copia, ajuste y resaltado Highlight.js | lenguajes fuera de `LANGS` caen a texto plano |
| HTML/Markdown | HTML local en iframe; Marked con eliminación parcial de nodos/atributos | scripts HTML actualmente permitidos; debe cambiarse a vista estática |
| Minecraft | MCPACK/MCADDON/MCWORLD/MCTEMPLATE/JAR, manifiestos, texturas, skins, NBT Bedrock | sin LevelDB/terreno; faltan Java NBT, MCA, SCHEM, LITEMATIC y MRPACK |
| 3D | GLB/GLTF/FBX/3DS/DAE/3MF por Three.js; STL/OBJ/PLY con parsers C# a GLB | `.gltf` con recursos externos está limitado; PLY contiene error de índices |
| Comprimidos | ZIP/CBZ/EPUB/APK/JAR/WHL/VSIX/XPI y paquetes MC; lectura interna limitada a 64 MB | no 7Z/RAR/TAR/GZ/BZ2/XZ/ZST/LZ4; límites no uniformes |
| Fuentes | `@font-face` para TTF/OTF/WOFF/WOFF2/TTC | sin metadatos tipográficos estructurados |
| SQLite | tablas/vistas, 128 columnas, páginas de 100, BLOB truncado | validación y ReadOnly/query_only presentes |
| Carpetas | tarjetas, miniaturas, historial interno y navegación | máximo 400 entradas y 60 miniaturas |

## 5. Hallazgos y limitaciones prioritarias

### Seguridad y privacidad

1. `ServidorAssets.cs:511` permite `script-src 'unsafe-inline' 'unsafe-eval'`; `vista.js:207` además usa sandbox con `allow-scripts`. La evolución debe desactivar JavaScript en HTML previsualizado y conservar solo render estático/CSS.
2. ZIP muestra nombres como texto y no extrae a disco, pero faltan límites comunes de ratio, total descomprimido, profundidad y cancelación. La entrada individual tiene límite de 64 MB.
3. `Convertidor3d` lee archivos completos en memoria y no impone un límite general de tamaño/vértices antes de listas grandes.
4. El visor de Markdown elimina varios vectores, pero los enlaces/imágenes deben quedar bajo la misma política local estricta.

### Correcciones funcionales detectadas por lectura

1. `Convertidor3d.cs:249` y `:285` restan uno a índices PLY que ya son base cero; las caras pueden descartarse.
2. OBJ no resuelve índices negativos relativos al final de la lista de vértices.
3. `MinecraftPackageReader.cs:142` guarda el nombre del icono de mundo en `iconIndex`, mientras el panel espera un índice entero.
4. `PreviewRouter.cs:131` clasifica cualquier contenedor `ftyp` como video; HEIC/AVIF y otras marcas deben distinguirse.
5. Las ramas `.docm` y `.xlsm` de la comprobación ZIP en `PreviewRouter.cs:106` son inalcanzables porque esos formatos ya se clasificaron como documento/hoja.
6. `MediaMiniaturas` intenta cerrar el proceso con `Close()` al cancelar/expirar; para un proceso sin ventana debe usarse cancelación real del árbol con `Kill(true)`.
7. `modelo.js` crea un `ResizeObserver` sin desconectarlo al cambiar de vista; `skin.js` sí contempla su liberación.

### Arquitectura y documentación

1. `PLAN_VISTIA.md` es histórico y menciona `CASOS_VISTIA_V3.md`, ausente. La lista vigente es `CASOS_VISTIA.md`.
2. README/RELEASE dicen «UIA antes que COM», pero `ShellSelection.cs` ejecuta ambas rutas en paralelo y toma la primera selección válida.
3. Reconocer una extensión no demuestra que el contenido se renderice. El catálogo final debe separar vista completa, parcial, metadatos, contenedor, texto, externa y no compatible.
4. `PreviewRouter` reconoce por firma solo cuando la extensión no es conocida; una extensión incorrecta puede dirigir al visor equivocado.
5. El proyecto no tiene todavía una solución modular ni proyectos `Vistia.Core`, `Vistia.Windows`, `Vistia.Linux` y `Vistia.Shared.UI` separados.

## 6. Auditoría visual y recursos

- La identidad actual papel cálido/tinta/terracota sí es propia y debe evolucionar, no sustituirse por negro/neón/glass genérico.
- Los botones WPF usan estilo predeterminado, bordes rectos y poca jerarquía; no existen recursos compartidos para hover/pressed/disabled ni animaciones de ventana.
- Los visores web tienen varios estilos de botón, radios de 4–18 px y reglas duplicadas para hojas, medios y estados.
- La barra exterior mezcla archivo, fijado, información, Minecraft, código, dividir, apertura y cierre sin menús agrupados.
- Las imágenes no tienen controles completos comunes de ajuste, tamaño real, rotación, volteo y restauración.
- Existe `prefers-reduced-motion` solo para la onda de audio; falta una política global.
- Tema claro/oscuro manual presente; no existe modo automático ni configuración por secciones.
- El botón Minecraft ya es especializado funcionalmente, pero usa el mismo tratamiento visual básico que los demás.

## 7. Dependencias y licencias localizadas

- Presentes: Three.js MIT, Skinview3d MIT/NOTICE, Ghostscript COPYING, Microsoft.Data.Sqlite MIT, SQLite dominio público y SQLitePCLRaw Apache-2.0.
- Cabeceras identificadas: Highlight.js 11.12.0 BSD-3-Clause; JSZip 3.10.2 MIT o GPLv3; Lodash MIT; Marked 18.2.0 MIT; docx-preview Apache-2.0; tslib 0BSD; SheetJS 0.18.5 (licencia por documentar en archivo propio).
- Versiones oficiales comprobadas: .NET SDK 10.0.404/runtime 10.0.15 LTS activo; WebView2 1.0.4370.26; Magick.NET-Q16-x64 15.1.1 Apache-2.0; SQLitePCLRaw 3.0.5 Apache-2.0; Avalonia 12.2.1; Avalonia.Controls.WebView 12.1.2; SharpCompress 1.0.0 MIT con destino net10.0.
- Faltan archivos de licencia/procedencia completos para varias bibliotecas JS, Draco, meshopt, fflate, ag-psd y pptx-preview. No deben darse por cubiertas solo porque el archivo minificado contiene una cabecera.

## 8. Arquitectura aprobada para implementación

Dirección conservadora, sin reescritura de WPF ni migración destructiva:

```text
Vistia.Core (net10.0)
├─ detección, proveedores y contratos
├─ configuración, caché y registro común
├─ imágenes, multimedia, SQLite, Minecraft y parsers seguros
└─ límites de archivos/contenedores

Vistia.Windows (WinExe existente)
├─ conserva activación, selección, bandeja, WebView2 y ventanas
└─ referencia Vistia.Core sin duplicar motores

Vistia.Linux (Avalonia 12.2.1)
├─ NativeWebView 12.1.2 (WPE o WebKitGTK)
├─ Nemo Actions como primera integración
└─ paquetes/integraciones por sistema

Vistia.Shared.UI
├─ Assets HTML/CSS/JS existentes como fuente única
└─ adaptador de mensajes para WebView2 y NativeWebView
```

NativeWebView está documentado con WPE WebKit preferente y WebKitGTK como fallback. Nemo usará `%F` con `Quote=double`. No se implementará un interceptor global de Espacio en Linux: la integración oficial sólida será contextual.

## 9. Validación y límites de esta etapa

- Compilación base Windows: correcta, 0/0.
- Sintaxis del JS heredado modificado: `node --check` correcto.
- No se ejecutó la aplicación, ningún caso de `CASOS_VISTIA.md`, ninguna distribución Linux ni ningún archivo de formatos.
- Las capacidades de Avalonia/NativeWebView y SharpCompress proceden de documentación oficial aportada por Cami y verificación de versiones en NuGet; requieren compilación y, después, prueba real de Cami en Linux.

## 10. Resultado de las etapas 2–7 — 2026-12-01

### Arquitectura entregada

- `Vistia.Core` contiene detección, proveedores, configuración, registro, contenedores, imágenes, multimedia, SQLite, Minecraft, parsers 3D y el generador JSON común.
- `Vistia.Windows.csproj` conserva WPF, WebView2, bandeja, selección Shell/UIA y activación de 1.0.7. Ya no duplica el generador de estado.
- `Vistia.Linux` contiene Avalonia/NativeWebView, servidor loopback, instancia Unix y menús nativos.
- `Vistia.Shared.UI` vincula los mismos Assets y excluye Ghostscript Windows de Linux.

### Formatos y seguridad

- Catálogo de proveedores con siete niveles; extensión y firma se evalúan por separado. ISO-BMFF distingue AVIF, HEIC/HEIF, CR3, audio MP4, QuickTime y video. Se añaden firmas JXL, contenedores, fuentes, imágenes, 3D y binarios.
- SharpCompress 1.0.0 integra 7Z/RAR/TAR/GZ/BZ2/XZ/ZST/LZ4. Los límites comunes son 64 MB por entrada, ratio 200:1, 1.500 filas/10.000 examinadas, bloqueo zip-slip y cero extracción a disco.
- PLY corrige índices base cero y tamaños de propiedades; OBJ admite índices negativos; STL/OBJ/PLY tienen límite de 256 MB y un millón de triángulos de salida.
- Magick tiene límite de 512 MB de entrada/memoria y dimensiones máximas. HTML previsualizado queda sin scripts, formularios ni red. El visor propio conserva sus scripts locales, sin `unsafe-eval`.

### Interfaz

- Acento `#FFC93C`, tinta `#2B241C`, papel/terracota, estados de botones, animaciones reducibles y menús agrupados.
- Rotación/reflejo/restauración de imagen web y nativa, insignia de compatibilidad, tema auto/claro/oscuro y controles deshabilitados cuando no aplican.
- Los detalles están en `INFORME_VISUAL.md` y `FORMATOS_COMPATIBLES.md`.

### Verificación técnica final

- Windows Release: **0 errores y 0 advertencias**.
- Linux `linux-x64` Release: **0 errores y 0 advertencias**.
- `node --check Assets/app/vista.js`: correcto.
- Publicación Windows local: `Vistia.exe` + Assets, nativos Magick/WebView2/SQLite.
- Publicación Linux autocontenida: apphost `vistia`, Magick.Native-Q16-x64.dll.so, libe_sqlite3.so, Skia/HarfBuzz y runtime.
- DEB local: estructura ar/control/data, 338 miembros, rutas seguras, contenido requerido, enlace y permisos Unix verificados. No se instaló ni ejecutó en Linux.

### Entrega y pendientes

Se prepara la release 1.2.7 solicitada por Cami con Setup Windows, ZIP portable y DEB Linux, todos con `SHASUMS256.txt`. La rama/release 1.0.7 y sus artefactos históricos se conservan. Cami debe ejecutar A01–G07 según regresión necesaria y los nuevos H01–H38. Las distribuciones, motores WebKit y formatos no se declaran probados. Los avisos de terceros incluidos se enumeran en `DEPENDENCIAS_Y_LICENCIAS.md`.

Powered by Cami-OS · cami4844
