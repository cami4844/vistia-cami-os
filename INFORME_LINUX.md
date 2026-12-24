# Vistia 1.3.0 para Linux — implementación y guía de validación

Fecha: 2026-12-24. Objetivo: **Linux Mint Cinnamon/Nemo**, conservando Windows intacto. La compatibilidad real por distribución queda sujeta a validación. En 1.3.0 el host Linux suma historial atrás/adelante, migas, navegación de ZIP interno, estado compartido con el visor y la interfaz Asfalto/Lienzo; `linux-x64` compila sin errores ni advertencias y el DEB se regenera. La ejecución real en Linux sigue pendiente de Cami.

## 1. Qué está implementado

- `Vistia.Linux`: Avalonia 12.2.1, escritorio clásico y tema Fluent adaptado a la identidad Vistia.
- `Avalonia.Controls.WebView` 12.1.2 con `NativeWebView`: WPE WebKit preferente y WebKitGTK como reserva, según el motor disponible.
- Servidor HTTP exclusivo en `http://127.0.0.1:<puerto>`; no abre una interfaz de red externa. Recursos locales, rangos HTTP, identidad de archivo y JSON compartido con Windows.
- Apertura de uno o varios archivos, navegación, historial de carpetas/contenedores, información, apertura externa, pantalla completa y tema auto/claro/oscuro.
- Instancia única mediante socket Unix local; una segunda ejecución entrega las rutas a la existente.
- Núcleo compartido: formatos, contenedores SharpCompress, Magick.NET, SQLite ReadOnly, parsers 3D, multimedia FFmpeg y los mismos HTML/CSS/JS.
- Paquete DEB autocontenido linux-x64: no exige instalar el runtime .NET por separado. Sí instala dependencias nativas del sistema.
- Integración principal Nemo con `%F` y `Quote=double`; plantillas para Nautilus, Dolphin y Thunar.

## 2. Estado de verificación

| Elemento | Estado comprobado |
|---|---|
| Compilación Linux Release `linux-x64` | **0 errores y 0 advertencias** |
| Recursos HTML/CSS/JS compartidos | Incluidos en publicación; Ghostscript Windows excluido del paquete Linux |
| Ejecución en Mint/Ubuntu/Debian real | **No realizada por el agente; pendiente de Cami** |
| WPE/WebKitGTK, X11/Wayland, códecs y GPU | Pendiente de anotar el backend y resultado reales |
| Nemo/Nautilus/Dolphin/Thunar | Configuración implementada; expansión real pendiente |
| DEB, menú, icono y desinstalación gráfica | Estructura preparada; instalación pendiente de Cami |
| Fedora/RPM, Flatpak, AppImage | No incluidos en esta entrega; no se afirma compatibilidad de paquete |

## 3. Instalación gráfica prevista en Linux Mint

1. Copiar `vistia-cami-os_1.3.0_amd64.deb` al equipo Mint de prueba.
2. Abrir el archivo con el instalador de paquetes de Mint, revisar el aviso de paquete local sin firma de código y pulsar **Instalar paquete**. El gestor debe resolver WebKitGTK, FFmpeg, Ghostscript y demás dependencias.
3. Abrir **Vistia** desde el menú de aplicaciones. También se puede elegir un archivo en Nemo → clic derecho → **Vista previa con Vistia**.
4. Para probar varios archivos, seleccionarlos en Nemo y usar la misma acción. Los botones Anterior/Siguiente deben recorrer esa selección.
5. Para desinstalar, abrir el **Administrador de software**, buscar `vistia-cami-os` y usar **Desinstalar/Eliminar**. La desinstalación normal del DEB no borra configuración ni caché personal.

Datos personales que no toca el desinstalador:

- `~/.config/Vistia/config.json` (o la carpeta `Vistia` bajo la ruta de configuración que asigne .NET).
- `~/.local/share/Vistia/` y sus cachés/registros, según las carpetas especiales de .NET.
- Los archivos originales previsualizados nunca se modifican.

El paquete no añade una desinstalación con borrado destructivo de datos. Conservar datos personales es el comportamiento predeterminado.

## 4. Dependencias nativas declaradas

`libgtk-3-0`, `libwebkit2gtk-4.1-0`, `libsoup-3.0-0`, `libx11-6`, `fontconfig`, `ffmpeg`, `ghostscript`, `xdg-utils`, `zlib1g`, `libssl3` e ICU. WPE puede usarse si ya está presente; el DEB no fuerza WPE en distribuciones que no lo empaquetan.

Si el instalador no puede resolver una dependencia, Cami debe anotar el nombre exacto y la versión de Mint/Ubuntu/Debian. No se debe sustituir silenciosamente por una biblioteca ABI distinta.

## 5. Integraciones por gestor

### Nemo — objetivo principal

El DEB instala `/usr/share/nemo/actions/vistia.nemo_action`:

```ini
Exec=vistia --preview %F
Selection=any
Extensions=any;
Quote=double
```

Esto conserva rutas con espacios y Unicode según el mecanismo documentado de Nemo. La acción no intercepta Espacio globalmente.

### Nautilus

Plantilla: `packaging/linux/nautilus/Vistia`. Para una prueba por usuario se instala como `~/.local/share/nautilus/scripts/Vistia`, con permiso de ejecución. Usa `NAUTILUS_SCRIPT_SELECTED_FILE_PATHS`, separa por salto de línea y conserva cada ruta como argumento independiente.

### Dolphin

Plantilla: `packaging/linux/dolphin/vistia-servicemenu.desktop`. Ubicación de prueba por usuario: `~/.local/share/kio/servicemenus/`. En versiones KDE que aún usen `kservices5/ServiceMenus`, Cami debe anotar la variante; no se instala en ambas a ciegas.

### Thunar

Plantilla: `packaging/linux/thunar/vistia-uca.xml`. El elemento `<action>` debe combinarse con `~/.config/Thunar/uca.xml`; **no se reemplaza ese archivo personal completo**.

## 6. Teclado y foco

Dentro de la ventana Linux: Ctrl+O abre, Ctrl+I muestra información, flechas navegan y F11 alterna pantalla completa. La activación global con Espacio en el gestor **no se implementa**: no existe una API oficial estable equivalente al mecanismo Windows sin interceptores globales y riesgo de interferir con escritura. La integración contextual es la vía aprobada.

## 7. Seguridad y límites específicos

- Solo loopback IPv4; las peticiones no loopback reciben 403.
- `/file`, `/zipfile`, SQLite y multimedia comprueban identidad cuando se entrega `id`; una carga antigua no debe servir el archivo nuevo.
- HTML local: `sandbox` sin permisos y CSP `script-src 'none'`, sin formularios ni conexiones.
- Enlaces externos: solo HTTP/HTTPS y tras clic explícito, mediante `xdg-open`.
- Socket de instancia: permisos de lectura/escritura solo para el usuario; se elimina al salir normalmente.
- Contenedores: 64 MB por entrada, ratio máximo 200:1, rutas traversal bloqueadas y sin extracción a disco.
- Registro: `%LOCALAPPDATA%/Vistia/registro.log` en Windows; en Linux, la carpeta `Vistia/registro.log` bajo los datos locales que asigne .NET. El registro puede contener nombres de archivo; no se envía a ningún servicio.

## 8. Qué anotar en la primera prueba de Cami

1. Distribución y versión, Cinnamon/GNOME/KDE/XFCE, X11 o Wayland.
2. Resultado del instalador gráfico y dependencias exactas si falla alguna.
3. Backend NativeWebView observado, render, fuentes, PDF y reproducción de MP4/WebM/MP3.
4. Nemo con selección múltiple, espacios, tilde, eñe y Unicode.
5. PNG/JPEG, HEIC/AVIF/JXL/RAW, 7Z/RAR/TAR/GZ y una entrada bloqueada.
6. Tema automático, menús, rotación/reflejo/restauración y segunda instancia.
7. Desinstalación gráfica y confirmación de que conserva los datos personales.

Los casos ejecutables están en `CASOS_VISTIA.md`, sección H. Ninguno se da por probado en este informe.
