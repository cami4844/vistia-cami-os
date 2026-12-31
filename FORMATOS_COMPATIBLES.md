# Vistia — formatos y compatibilidad real

Fecha de implementación: **2026-12-01**. Rama: `evolucion/multiplataforma`.

Este catálogo describe lo que el código intenta ofrecer y sus límites. **No certifica que cada formato haya sido probado.** Windows y Linux compilan; Cami debe ejecutar los casos E01–E18 y H01–H38 de `CASOS_VISTIA.md`. No hay telemetría, cuentas ni ejecución del contenido previsualizado.

## Niveles usados en la interfaz

| Nivel | Significado |
|---|---|
| PREVISUALIZACIÓN COMPLETA | Existe una ruta de imagen directa prevista para ese formato; no significa que todos los archivos o variantes sean válidos. |
| PREVISUALIZACIÓN PARCIAL | Hay render o reproducción, pero depende del motor, códec, delegado o de una variante del formato. |
| METADATOS | Se muestran nombre, tamaño, fechas y los metadatos disponibles; no se promete render. |
| EXPLORAR CONTENEDOR | Se listan entradas y se abren solo las compatibles, sin extraer el paquete a disco. |
| TEXTO | Se muestra texto/código con límites, no el resultado de ejecutarlo. |
| APERTURA EXTERNA | Se delega en la aplicación elegida por el usuario, siempre bajo una acción explícita. |
| NO COMPATIBLE | Se reconoce el formato o la extensión, pero no hay decodificador integrado. Se conservan metadatos y apertura externa. |

La insignia del visor distingue estos niveles. Reconocer una firma no equivale a poder decodificar el archivo.

## Imágenes

| Formatos | Nivel | Implementación y límite |
|---|---|---|
| PNG, JPEG/JPE, BMP/DIB, ICO, TIFF, WDP | COMPLETA | WPF en Windows; navegador en Linux. La orientación EXIF se aplica en la ruta nativa Windows. |
| GIF, WebP, SVG/SVGZ | COMPLETA / PARCIAL según variante | Elemento de imagen del navegador. Un SVG se carga como imagen, no como documento con scripts. SVGZ requiere validación concreta. |
| AVIF | PARCIAL | Marca `ftyp=avif/avis` reconocida. Windows usa el navegador; Linux intenta Magick.NET para no depender del soporte AVIF de WebKit. |
| HEIC, HEIF, HIF | PARCIAL | Marcas HEIF diferenciadas de video ISO-BMFF. Conversión local a PNG con Magick.NET si su delegado HEIF está disponible. |
| JXL | PARCIAL | Se reconocen codestream `FF 0A` y contenedor JXL. La imagen depende del delegado JPEG XL. |
| DNG, CR2, CR3, CRW, NEF, NRW, ARW, SRF, SR2, ORF, RW2, RAF, PEF, RAW, ERF, KDC | PARCIAL | RAW por Magick.NET/delegados; TIFF y CR2 se distinguen por firma. La salida es una imagen de vista, no revelado RAW editable. |
| JP2/J2K/JPF/JPX/J2C, QOI, TGA, DDS, EXR, HDR, XBM, XPM, XCF | PARCIAL | Magick.NET, primer fotograma/imagen de vista y conversión a PNG en caché. |
| PSD | PARCIAL | ag-psd: imagen combinada si existe o nombres de capas. No es un editor Photoshop ni renderiza todos los ajustes. |
| PSB | PARCIAL | Ruta Magick.NET; no se equipara a todas las funciones de PSD. |
| AI, EPS/EPSF, PS | PARCIAL | Magick.NET + Ghostscript. AI con cabecera PDF puede abrirse como PDF. Windows incluye Ghostscript; el DEB lo declara como dependencia. |
| KTX/KTX2, BASIS, ASTC, PVR | NO COMPATIBLE | Reconocimiento/tarjeta de metadatos. No se anuncia decodificación de texturas GPU. |

**Límites de conversión:** archivo de entrada máximo 512 MB; memoria Magick 512 MB; ancho/alto máximos 32.768 px; salida de vista máxima 4.096 px por lado. El original nunca se reescribe. Las imágenes web y nativas permiten girar ±90°, reflejar horizontal/vertical y restablecer; esas transformaciones solo afectan a la presentación.

## Audio y video

| Formatos | Nivel | Implementación y límite |
|---|---|---|
| MP4, M4V, MOV, WebM, MP3, WAV, OGG/OGA, FLAC, M4A, AAC, OPUS | PARCIAL | Reproducción directa cuando el motor y los códecs lo permiten. `ftyp` distingue audio MP4, QuickTime y HEIF. |
| MKV, AVI, WMV, FLV, MPG/MPEG, TS/M2TS/MTS, VOB, 3GP/3G2, DIVX, RM/RMVB, WMA, AIFF/AIF, APE | PARCIAL | Preparación mediante FFmpeg: remux o transcodificación según el caso. FFmpeg/ffprobe son dependencias externas. |

Controles existentes: progreso, búfer, volumen, velocidad, bucle, miniaturas, pantalla completa y PiP cuando el navegador lo ofrece. WebKitGTK/WPE y sus códecs requieren una matriz específica en Linux; no se hereda la compatibilidad de Edge/WebView2.

## Documentos, texto y datos

| Formatos | Nivel | Implementación y límite |
|---|---|---|
| PDF | PARCIAL | Visor PDF del motor web. Los controles pueden variar entre WebView2 y WebKit. |
| DOCX/DOCM/DOTX/DOTM | PARCIAL | Texto instantáneo propio y docx-preview bajo demanda. Macros no se ejecutan; no es una reproducción perfecta de Word. |
| XLSX/XLSM/XLSB/XLS/CSV/TSV/TAB/ODS | PARCIAL | SheetJS. Máximo 128 MB de entrada; vista rápida de 5.000 filas y 200 columnas por hoja. Fórmulas/macros no se ejecutan. |
| PPTX/PPTM/PPSX/PPSM/POTX/POTM | PARCIAL | Texto de láminas y pptx-preview bajo demanda. Animaciones, transiciones y objetos complejos pueden no reproducirse. |
| DOC, PPT, RTF | METADATOS | Sin render integrado nuevo. Apertura externa; no se ejecutan macros. XLS sí conserva la ruta SheetJS. |
| ODT, ODP | EXPLORAR CONTENEDOR | Se exploran como ZIP OpenDocument; no se anuncia render de oficina. |
| HTML/HTM/XHTML | PARCIAL | Vista estática y código/dividido. JavaScript, formularios y red desactivados mediante sandbox + CSP. |
| Markdown | PARCIAL | Marked con saneamiento; enlaces http/https solo se abren fuera tras clic explícito. Imágenes remotas bloqueadas por CSP. |
| TXT/código/configuración/subtítulos | TEXTO | Primeros 4 MB y hasta 12.000 líneas; búsqueda, copia, ajuste y resaltado cuando el lenguaje está registrado. |
| SQLite DB/SQLITE/SQLITE3/S3DB | PARCIAL | Firma SQLite obligatoria, apertura ReadOnly y `query_only`; tablas/vistas y páginas de 100 filas. La base nunca se modifica. |
| TTF/OTF/WOFF/WOFF2/TTC | PARCIAL | Muestra con `@font-face`; no hay todavía panel tipográfico estructurado completo. |

## Contenedores

| Formatos | Nivel | Implementación |
|---|---|---|
| ZIP, JAR, APK, WHL, VSIX, XPI, CBZ, EPUB | EXPLORAR CONTENEDOR | `System.IO.Compression` para ZIP; lectura interna bajo demanda. |
| MCPACK, MCADDON, MCWORLD, MCTEMPLATE | EXPLORAR CONTENEDOR / PARCIAL | ZIP + manifiestos, texturas, skins y NBT Bedrock disponible. No hay LevelDB ni render de terreno. |
| MRPACK | EXPLORAR CONTENEDOR | ZIP genérico; no se anuncia soporte completo del manifiesto Modrinth. |
| 7Z, RAR, TAR/TGZ, GZ, BZ2/TBZ2, XZ/TXZ, ZST/ZSTD/TZST, LZ4 | EXPLORAR CONTENEDOR | SharpCompress 1.0.0 mediante Reader/streaming. RAR sólido depende de esa API. |

Límites uniformes:

1. Hasta 1.500 filas visibles y 10.000 entradas examinadas; si el total no es exacto se declara.
2. Máximo 64 MB reales por entrada abierta; no se escribe ninguna entrada a disco.
3. Se bloquea una apertura con razón declarada de descompresión mayor que 200:1.
4. Rutas absolutas, unidades Windows, NUL y segmentos `..` quedan señalados y bloqueados (zip-slip).
5. No se abren contenedores anidados recursivamente. No se ejecutan instaladores, scripts ni binarios internos.
6. Un archivo cifrado o corrupto produce un error; no se promete descifrarlo ni recuperarlo.
7. SQLite, imágenes extendidas y HTML dentro de un contenedor tienen una ruta limitada: SQLite/extendidas se muestran como tarjeta y HTML como texto. Esto evita presentar como completo lo que el host no puede servir correctamente.

## Modelos 3D y otros binarios

| Formatos | Nivel | Implementación y límite |
|---|---|---|
| GLB/GLTF, FBX, 3DS, DAE, 3MF | PARCIAL | Three.js y loaders locales. Recursos externos de GLTF, materiales y extensiones pueden quedar limitados. |
| STL, OBJ, PLY | PARCIAL | Parsers propios a GLB. OBJ admite índices negativos; PLY admite ASCII/binary_little_endian y usa índices base cero. PLY big-endian no se anuncia como compatible. STL muestra además metadatos ASCII/binario, triángulos y límites. |
| G-code (`GCODE`, `GCO`, `NC`) | PARCIAL | Trazados de extrusión G0/G1/G2/G3 con three.js, coloreados por capa, metadatos de capas/segmentos/filamento y vista «Original» acotada a 256 KB. Arcos se aproximan por segmento y se omiten trayectos sin extrusión cuando hay extrusión. |
| BLEND, USD/USDA/USDC/USDZ, STEP/STP, IFC | METADATOS | Sin render propietario integrado. |
| NBT, MCA/MCR, SCHEM/SCHEMATIC, LITEMATIC | METADATOS | Reconocimiento y tarjeta; no hay todavía visor Java de terreno/schematics. |
| Ejecutables PE/ELF y binarios desconocidos | METADATOS | Tarjeta y apertura externa. Vistia no los ejecuta como parte de la vista previa. |

## Comprobación pendiente

La prueba válida exige archivo real, sistema, motor, resultado y captura. Las muestras corruptas, cifradas, de bombas de compresión y de límites deben ser archivos de laboratorio creados para esa prueba, nunca datos personales. Compilación y análisis estático no sustituyen esa validación.
