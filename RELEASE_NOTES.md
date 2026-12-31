# Vistia 1.3.1

**Vistia · Powered by Cami-OS** — ampliación aditiva sobre 1.3.0. Ninguna capacidad anterior se elimina ni se reescribe: se añaden pestañas «Vista previa» / «Original», edición acotada de texto, navegación por carpetas internas de ZIP y metadatos de STL.

## Novedades

- **Pestañas «Vista previa» y «Original»** en los visores visuales (imágenes web, skins Minecraft, modelos 3D, hojas/CSV, Markdown, PSD y tarjetas de binarios):
  - Imágenes: vista limpia con girar ±90°, reflejos y restablecer; «Original» muestra la imagen sin transformar, sus píxeles y metadatos.
  - Skins Minecraft: se conserva el visor 3D de personaje, animación y capas; «Original» muestra la textura PNG sin modelo.
  - STL: vista 3D con giro y zoom, más metadatos originales (ASCII o binario, triángulos, encabezado, límites de la caja y unidades no declaradas); «Original» muestra el código fuente del STL ASCII (hasta 256 KB) o metadatos con hex de los primeros 256 bytes en binario, sin cargar el archivo entero en la vista.
  - CSV y binarios: «Original» muestra el texto original o un volcado hexagonal acotado, nunca ejecuta contenido.
- **Edición integrada y segura**, solo para `.txt`, Markdown, código fuente y `.csv` (lista blanca de `Vistia.Core` y límite de 4 MB):
  - Botón «Editar» arriba, «Guardar» con confirmación explícita y «Ctrl+S».
  - Aviso claro si se cambia de archivo con cambios sin guardar; el texto anterior nunca se guarda sobre el archivo nuevo.
  - Escritura atómica con conservación de BOM y saltos de línea; los demás formatos son estrictamente de solo lectura.
- **Navegación real por carpetas dentro de ZIP** con índices de entrada originales, migas internas y límite de lectura directa de 64 MB sin extraer el paquete.
- **«Extraer copia para editar»** en entradas editables de un comprimido: crea una copia en `%LOCALAPPDATA%\Vistia\extraidos\` y la abre para editar, sin modificar jamás el ZIP.
- **Iconos SVG propios, uno por archivo** en `Assets/iconos/` (42 símbolos), teñidos por máscara CSS con el tema activo. Todas las barras, pestañas, botones, categorías y controles de imagen/skin usan esos archivos; ya no hay SVG en línea repetidos.
- **Barra limpia y submenús «⋯»**: solo las dos pestañas «Vista previa» / «Original» y la acción principal permanecen a la vista; edición, extracción, información y apertura externa se agrupan en un submenú **⋯**. Lo mismo en la barra de imagen (girar ±90° visibles, reflejos y restablecer en **⋯**), código (búsqueda visible, resto en **⋯**), editor y controles de skin. Al estrechar la ventana se ocultan los textos dejando iconos con tooltip y, en ventanas muy pequeñas, las pestañas también pasan al submenú **⋯**: nada se amontona ni queda desordenado.
- **G-code 3D (`.gcode`, `.gco`, `.nc`)**: visor de trayectorias con three.js, coloreado por capa, giro y zoom, rejilla y ejes X/Y/Z, panel de previsualización con **capas, tiempo estimado, filamento, segmentos y coordenadas X/Y/Z**, además de pestaña «Original» con el código fuente acotado. Se completa así la cobertura de 3D junto a STL, GLB, GLTF, OBJ, PLY, FBX, 3DS, DAE y 3MF, todos con ejes y coordenadas de su caja.
- **3D siempre como modelo, nunca como código**: en STL, GLB, GLTF, OBJ, PLY, FBX, 3DS, DAE, 3MF y G-code la vista por defecto renderiza el objeto 3D con ejes X/Y/Z y su panel de coordenadas; el código y los metadatos originales (fuente ASCII/STL, G-code o hex acotado) se abren desde la opción «Ver código y datos originales» del submenú **⋯**, sin tab que confunda la vista. Se habilitaron `data:` y `wasm-unsafe-eval` en la CSP para GLTF autocontenido, 3MF y GLB con Draco.
- **Word (DOCX) con formato real por defecto**: páginas con márgenes, colores, títulos, tablas con encabezados y filas alternas, imágenes y estilos, como al abrir Word pero sin arrancarlo; el texto rápido queda como opción del submenú **⋯**.
- **Vídeo y audio con todas sus opciones en «⋯»**: bucle, velocidad (0.5× a 2×), imagen en imagen, pantalla completa y fijar vista, además de los controles de reproducción, volumen, búsqueda y miniaturas.
- **Imágenes con más funciones**: girar ±90° visibles y, en «⋯», copiar PNG al portapapeles, guardar como PNG, reflejos, restablecer e información; en la vista nativa WPF también hay «Copiar imagen» y «Guardar como PNG…».
- **Carpetas con vista interior**: panel doble con lista de archivos y tamaños a la izquierda y vista rápida a la derecha (imágenes, Markdown con formato, JSON formateado, texto y código), ficha de información y botón «Abrir vista completa»; el servidor sirve solo hijos directos seguros mediante `/carpeta-archivo`.
- **Botón «Información»** en la barra del visor, disponible para todos los formatos: nombre, tamaño, modificación, formato detectado, compatibilidad, dimensiones, metadatos STL/G-code, resumen ZIP y datos de paquetes Minecraft, con acceso directo a abrir con la app del sistema.
- **Paridad Windows / Linux** en el contrato de estado (`editable`, `meta3d`), endpoints locales (`/guardar-texto`, `/raw`, `/zip-carpeta`, `/zip-extraer`, `/iconos/`) y controles del visor web.

## Seguridad y límites

- Lista blanca por extensión + modo detectado + comprobación de NUL + máximo de 4 MB antes de habilitar edición.
- Comprobación de `archivoId` en cada guardado para evitar sobrescribir un archivo que cambió mientras estaba abierto.
- Los comprimidos siguen bloqueando rutas con traversal, razones de descompresión >200:1 y entradas >64 MB.
- HTML y Markdown siguen saneados con DOMPurify y marcos aislados; CSP sin `'unsafe-inline'` en scripts.

---

# Vistia 1.3.0

**Vistia · Powered by Cami-OS** — visor universal local para Windows y paquete Linux x64. Windows pasa a publicarse autocontenido y estrena el rediseño Asfalto/Lienzo y el teclado completo del visor.

## Descargas

- **Windows recomendado:** `Vistia-1.3.0-Setup.exe`. Instalación por usuario, accesos directos y comprobación de WebView2; solo descarga Microsoft Edge WebView2 Runtime si falta. No pide instalar .NET.
- **Windows portable:** `Vistia-1.3.0-win-x64.zip`. Carpeta `Vistia-1.3.0-win-x64` con `Vistia.exe`, DLL nativas, `runtimes\`, `Assets\` y `LEEME_VISTIA.md`.
- **Linux x64:** `vistia-cami-os_1.3.0_amd64.deb`. Runtime .NET incluido, integración Nemo y dependencias del sistema (WebKitGTK, FFmpeg, Ghostscript).
- **Hashes:** `SHA256SUMS.txt`.

## Novedades

### Windows autocontenido

- `Vistia.Windows` se publica con `SelfContained=true` y `PublishSingleFile=true` para `win-x64`: el runtime .NET 10 x64 viaja dentro de `Vistia.exe`; las DLL nativas (Magick.NET, SQLite, WebView2Loader, WPF) y `Assets\` acompañan al ejecutable.
- WebView2 fijado a **1.0.4402.50**. El Setup dejó de descargar .NET Desktop Runtime: solo comprueba o instala WebView2.
- `Vistia.exe` con versión de archivo **1.3.0.0**, producto Vistia y compañía Cami-OS.

### Interfaz Asfalto / Lienzo

- Paleta de la aplicación: dorado `#FFC93C`, tinta `#2B241C`, verde `#76F75E`, cian `#94F0F6`, naranja `#FF762B`, Asfalto `#0D0E0F` y Lienzo `#F3F4F1`.
- Hojas `tintero.css`, `media.css` y `minecraft.css` reescritas: superficies planas, radios por rol (píldora en acciones, 12 en tarjetas, 4–8 en UI densa), un acento racionado por pantalla, sombras con alfa máximo 0.12 y nada de mayúsculas decorativas.
- Movimiento con curvas `cubic-bezier(0.22,1,0.36,1)` y Material `(0.2,0,0,1)`; solo `transform`, `opacity` y `clip-path`; hover bajo `@media (hover:hover) and (pointer:fine)`; `prefers-reduced-motion` real (≤150 ms); sin `ease-in` ni `transition: all`.
- Contraste: todos los tokens CSS de ambos temas llegan a 4.5:1 o más. En WPF se añaden `AcentoTexto`, `FocoPrimario` e `InfoAcentoTexto` (`#7A5600` en claro, `#FFC93C` en oscuro) para texto, bordes y foco, con contraste ≥5.2:1 en claro y ≥7.3:1 en oscuro y foco visible de 2 px.
- `VistaInicio`, `VentanaInfo`, `PreviewWindow` y el menú de bandeja revisados: etiquetas en sentence case, atajos legibles, submenú **Tema** (Automático, Claro, Oscuro) en la bandeja y radio de menú de 8 px.
- Iconos SVG propios en los botones de navegación del visor (atrás, adelante, subir) y tamaños de fuente de 12 px o más.

### Navegación

- Historial único atrás/adelante compartido por botones laterales, `Alt+←/→`, botones laterales del ratón (X1/X2) y migas clicables.
- Subir de carpeta desde el botón lateral y la cabecera; volver a la carpeta de origen o al ZIP interno desde las vistas de código, Markdown, ZIP, carpetas y demás modos.
- Las migas muestran la ruta de navegación actual y se desplazan dentro de la cabecera cuando la ventana es estrecha.
- `GeneradorEstado` emite `volverCarpeta` en los modos que se abren desde el explorador de carpetas de Vistia, no solo en el modo Carpeta.

### Teclado y búsqueda

- El foco vuelve a la WebView al recibir `listo`; las teclas dejan de perderse entre el host y el visor. `vista.js` incorpora guardas para edición, campos de texto, reproductor y controles interactivos.
- Atajos del visor: `←/→` archivo anterior/siguiente, `Alt+←/→` historial, `Enter`, `Ctrl+F` fijar o buscar en código, `Ctrl+I` información, `Ctrl + + / − / 0` zoom, `F11` pantalla completa, `Escape` cerrar.
- Búsqueda en código: foco automático en el campo, contador de coincidencias, línea resaltada, `Enter` para la siguiente, `Escape` que primero sale del campo y luego cierra, opciones **Ajustar líneas** y **Copiar** con confirmación «Copiado».
- El reproductor recibe las teclas de reproducción y búsqueda sin cambiar de archivo (`window.__mediaTecla`).
- `Espacio+V` solo abre selecciones desde el Explorador o diálogos de archivos: no alterna ni cierra una vista visible, dentro de la vista es inerte y fuera de contexto se ignora. Los campos de texto, IME y modificadores conservan su comportamiento.

### Formatos y visores

- **Markdown:** columna de lectura de 33 rem centrada con márgenes por elemento (párrafos, títulos, preformateados y tablas), sin desbordamiento horizontal en ventana de 560 px. El HTML del Markdown se sanea con **DOMPurify 3.2.6** incluido localmente.
- **Minecraft:** nueva vista de skin con canvas propio: Plano, Caminar, Girar, Segunda capa y modelo Slim/Classic; «Volver a imagen» regresa a la vista nativa.
- **DOCX/PPTX y paquetes Minecraft:** lectura con tope real de bytes (2 MB por lámina, 8 MB por documento, 4 MB para `level.dat`), sin fiarse del tamaño declarado en el ZIP; `iconIndex` de Minecraft pasa a ser el índice entero dentro del ZIP.
- **Multimedia y miniaturas:** los archivos se abren con `FileShare.ReadWrite | Delete` para no bloquear que el usuario los borre o renombre; una miniatura lenta del archivo anterior ya no contamina la caché del nuevo.
- Se conservan todos los formatos anteriores: imágenes, video, audio, PDF, Office, HTML estático, código, 3D, comprimidos, fuentes y SQLite en solo lectura.

### Seguridad y privacidad

- El puente del visor pasa a `Assets/app/arranque.js`, archivo propio que evita `'unsafe-inline'` en scripts.
- La CSP de `viewer.html` mantiene el hash SHA-256 del importmap y `style-src 'self' 'unsafe-inline'`.
- Enlaces externos solo mediante acción explícita; HTML local sin scripts, formularios ni red.
- Lecturas de contenedores con límites reales de bytes, sin extraer a disco.

### Linux x64

- `Vistia.Linux` suma historial atrás/adelante, migas, navegación de ZIP interno, estado de reproducción y la interfaz Asfalto/Lienzo compartida.
- `linux-x64` compila y publica con 0 errores y 0 advertencias; el DEB se regenera con `construir_deb.py`.
- La ejecución real en Linux Mint u otra distribución **no se ha probado** en esta ronda; queda pendiente de validación en un equipo Linux.

## Correcciones

- La vuelta a carpeta no se heredaba en modos distintos de Carpeta (código, ZIP, Markdown, etcétera); ahora aparece «Volver a la carpeta» y funciona en todos.
- El foco y las teclas entre WebView2 y el host se perdían al cambiar de vista o al abrir un reproductor; resuelto con el reenvío de teclas y las guardas por contexto.
- El texto de niveles de compatibilidad y las etiquetas de atajos pasan a sentence case.
- La columna Markdown tenía anchos distintos entre títulos, párrafos, tablas y bloques de código; ahora comparten el mismo ancho y centro.
- Las miniaturas del archivo anterior podían guardarse en la caché del archivo nuevo si tardaban en generarse; ahora se descartan.
- El lector de paquetes Minecraft usaba una ruta de archivo como `iconIndex`; ahora emite el índice entero correcto.
- Las lecturas de DOCX y PPTX no tenían tope efectivo frente a tamaños declarados falsamente; ahora copian como máximo los bytes permitidos.
- El contraste de hover y foco en tema claro de WPF era insuficiente sobre fondos claros; corregido con los recursos de acento de texto.

## Verificación técnica

- Windows Release: **0 errores y 0 advertencias**. Publicación `win-x64` autocontenida generada.
- Linux `linux-x64` Release y publish: **0 errores y 0 advertencias**.
- JavaScript propio de `Assets/app`: `node --check` sin fallos.
- Auditoría CSS: sin `ease-in`, `transition: all`, `Bahnschrift`, `text-transform: uppercase` ni `capitalize`; sombras con alfa ≤0.12; sin fuentes XAML por debajo de 12 px.
- Contraste de tokens CSS ≥4.5:1 en claro y oscuro; prueba de humo WPF de `VistaInicio` y `VentanaInfo` en ambos temas correcta.
- QA técnico del visor con DOM, CDP, UIAutomation y registro: navegación ←/→ y `Alt+←/→`, botones, migas, ZIP interno, volver a carpeta, búsqueda de código, Ajustar líneas, Copiar, `Ctrl+I`, zoom, `F11`, imagen nativa, audio (reproducción, pausa, búsqueda), skin de Minecraft y Markdown en claro, oscuro y 560 px sin desbordamiento horizontal.
- Setup, ZIP portable y DEB generados. ZIP validado por índice (incluye licencia de DOMPurify y LEEME); DEB verificado en estructura, contenido y permisos; carpeta portable probada desde una ruta limpia.
- No se tomaron capturas de pantalla en esta ronda; la valoración visual con capturas queda pendiente de Cami. El Setup no se instaló sobre la versión 1.2.7 del equipo de trabajo.

## Límites conocidos

- La ejecución real en Linux (Mint, Ubuntu, Debian u otras), WebKitGTK/WPE y la instalación del DEB requieren prueba en un equipo Linux; no se declara compatibilidad probada.
- El validador visual final con capturas en 390 px y 1440 px, claro y oscuro, queda pendiente de autorización de Cami.
- HTML se muestra deliberadamente estático; los scripts del documento no se ejecutan.
- Algunos formatos dependen de códecs, delegados o recursos externos y se presentan como parciales, metadatos o apertura externa.
- La instalación limpia del Setup en un equipo sin Vistia y la actualización sobre 1.2.7 no se ejecutaron en esta ronda; el arranque se comprobó con la carpeta portable.

**Full Changelog**: https://github.com/cami4844/vistia-cami-os/compare/v1.2.7...v1.3.0
