# Vistia 1.3.0 — dependencias, procedencia y licencias

Inventario actualizado el 2026-12-24. Las versiones NuGet se comprobaron con `dotnet list <proyecto> package --include-transitive`. Los textos de licencia y avisos se incluyen en `Assets/licenses` y viajan dentro de los paquetes Windows y Linux.

## 1. Plataforma y paquetes directos

| Componente | Versión restaurada | Uso | Licencia / aviso incluido |
|---|---:|---|---|
| .NET SDK / runtime | SDK 10.0.404; runtime 10.0.15 | Compilación y ejecución | MIT; `licenses/dotnet/LICENSE.txt` y `ThirdPartyNotices.txt`. Windows incluye el runtime autocontenido en la publicación y el DEB también. |
| Microsoft.Web.WebView2 | 1.0.4402.50 | Host Windows | `licenses/webview2/LICENSE.txt` y `NOTICE.txt`. El runtime Evergreen se instala por separado si falta. |
| Magick.NET-Q16-x64 / Core | 15.1.1 | Imágenes Windows/Linux | Apache-2.0; `licenses/magicknet-upstream/LICENSE.txt` y `licenses/magicknet/Notice.txt`, este último con ImageMagick 7.1.2-36 y avisos de delegados. |
| Microsoft.Data.Sqlite(.Core) | 11.0.0 | SQLite | MIT; `licenses/sqlite`. |
| SQLite | 3.53.4 transitivo | Motor de base de datos | Dominio público; texto incluido. |
| SQLitePCLRaw bundle/core/provider/config | 3.0.5 | Nativos SQLite | Apache-2.0; textos incluidos. |
| SharpCompress | 1.0.0 | 7Z/RAR/TAR/GZ/BZ2/XZ/ZST/LZ4 | MIT; `licenses/sharpcompress/LICENSE.txt`. |
| Avalonia / Desktop / Fluent | 12.2.1 | Host Linux | MIT; `licenses/avalonia/LICENSE.txt`. |
| Avalonia.Controls.WebView | 12.1.2 | NativeWebView Linux | MIT; `licenses/avalonia-webview/LICENSE.txt`. WPE/WebKitGTK son dependencias del sistema, no se copian al paquete. |
| FFmpeg / ffprobe | Externo, sin versión fijada | Multimedia | No se incluye un binario en esta entrega. El DEB usa FFmpeg del sistema; en Windows se utiliza el disponible en PATH. Las builds pueden ser LGPL/GPL según su configuración. |
| Ghostscript | Incluido en Windows; paquete del sistema en DEB | AI/EPS/PS | AGPL o licencia comercial Artifex; `Assets/ghostscript/COPYING` se conserva. |

## 2. Transitivos Linux relevantes

La restauración incluye Avalonia.FreeDesktop/AtSpi/HarfBuzz/Native/Skia/X11 12.2.1, SkiaSharp 3.119.4, HarfBuzzSharp 8.3.1.3, MicroCom.Runtime 0.11.7 y Tmds.DBus.Protocol 0.94.1. También aparecen activos de otras plataformas en el grafo NuGet, pero solo se empaquetan los archivos de linux-x64.

Avisos incluidos:

- `licenses/skiasharp/LICENSE.txt` — MIT.
- `licenses/harfbuzzsharp-LICENSE.txt` — MIT, copiado del paquete NuGet 8.3.1.3.
- `licenses/microcom/LICENSE.txt` — MIT.
- `licenses/tmds-dbus-protocol/LICENSE.txt` — MIT.
- `licenses/avalonia*` — cubre los componentes Avalonia correspondientes.

## 3. JavaScript incluido localmente

| Recurso | Versión identificada | Licencia y texto |
|---|---:|---|
| Three.js | r187 | MIT; `js/three/LICENSE`. |
| Skinview3d | 3.4.2 | MIT; `js/skinview3d/LICENSE` y `NOTICE.md`. |
| Highlight.js | 11.12.0 | BSD-3-Clause; `licenses/highlightjs/LICENSE.txt`. |
| JSZip | 3.10.2 | MIT o GPLv3, a elección; `licenses/jszip/LICENSE.txt`. |
| pako, dependencia indicada por JSZip | Bundle incluido | MIT; `licenses/pako/LICENSE.txt`. |
| Lodash | Bundle sin versión impresa | MIT; `licenses/lodash/LICENSE.txt`. |
| Underscore, base indicada por Lodash | Segundo aviso incluido | MIT; `licenses/underscore/LICENSE.txt`. |
| Marked | 18.2.0 | MIT; `licenses/marked/LICENSE.txt`. |
| DOMPurify | 3.2.6 | Apache-2.0 o MPL-2.0, a elección; `licenses/dompurify/LICENSE.txt`, copia del LICENSE de la etiqueta 3.2.6. |
| docx-preview | Bundle sin versión impresa | Apache-2.0; `licenses/docx-preview/LICENSE.txt`. |
| pptx-preview | 1.0.7 | ISC confirmado en `package.json` del tarball npm oficial; `licenses/pptx-preview/LICENSE.txt`. Autor declarado: `微信：_hit757_`. |
| SheetJS | 0.18.5 | Apache-2.0 confirmado en npm; `licenses/sheetjs/LICENSE.txt`. |
| ag-psd | Bundle sin versión impresa | MIT; `licenses/ag-psd/LICENSE.txt`. |
| tslib | Bundle sin versión impresa | 0BSD; texto de permiso incluido en su cabecera. |
| Draco | Activo de Three.js | Apache-2.0; `licenses/draco/LICENSE.txt`. |
| meshopt | Activo de Three.js | MIT; `licenses/meshopt/LICENSE.txt`. |
| fflate | Activo de Three.js | MIT; `licenses/fflate/LICENSE.txt`. |

La ausencia de una versión impresa en algunos bundles se declara sin inventarla. La licencia y el aviso de procedencia sí quedan incluidos.

## 4. Procedencia usada para completar los avisos

- Repositorios oficiales mediante GitHub CLI, con contenido raw de cada archivo `LICENSE`/`LICENSE.md`/`licence.md`.
- npm Registry para `pptx-preview@1.0.7`, `xlsx@0.18.5`, `ag-psd` y `docx-preview`; el tarball de pptx-preview se inspeccionó sin ejecutar scripts.
- Paquetes NuGet locales para WebView2, Magick.NET, HarfBuzzSharp y SQLitePCLRaw.
- Runtime .NET local para `LICENSE.txt` y `ThirdPartyNotices.txt`.

## 5. Estado para publicación

El inventario de licencias necesario para esta entrega quedó incorporado a los paquetes. No se modificó código de terceros ni se sustituyeron recursos. Las dependencias externas del sistema conservan sus propios gestores y avisos.

**Vistia 1.3.0 es una release solicitada expresamente por Cami. La validación funcional/visual no se sustituye por esta revisión documental; los casos pendientes están en `CASOS_VISTIA.md`.**
