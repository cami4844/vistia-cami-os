# Vistia — informe de evolución visual

Fecha: 2026-12-01. Alcance: Windows/WPF, Linux/Avalonia y visores HTML compartidos. **No se hicieron capturas ni pruebas visuales; Cami valida el resultado.**

## 1. Dirección conservada

No se sustituyó la aplicación por una plantilla oscura, paneles flotantes genéricos ni efectos de cristal. Se conserva el lenguaje papel/tinta/terracota y se refuerza la marca:

| Uso | Color |
|---|---|
| Papel claro | `#F7F1E7` |
| Papel secundario | `#EFE6D8` |
| Tinta / secundario de marca | `#2B241C` |
| Papel oscuro | `#1F1A16` |
| Superficie oscura | `#2A2420` |
| Acento Cami-OS | `#FFC93C` |
| Terracota | `#B94F2B` / `#C05A32` |
| Texto sobre acento amarillo | `#2B241C` |

El amarillo se usa en foco, selección y acciones activas. Los iconos y enlaces conservan terracota para no perder contraste sobre papel.

## 2. Cambios comunes

- Botones con estados `hover`, `pressed`, `disabled` y `focus-visible`.
- Transiciones de color/borde de 140 ms, entrada de vistas de 180 ms y retorno de transformación de imagen de 180 ms.
- `prefers-reduced-motion: reduce` reduce globalmente animaciones y transiciones; el reproductor conserva además su regla específica.
- Insignia inferior de compatibilidad: nivel, formato detectado, origen de detección y aviso mediante información del control.
- Contenedores con cabecera de columnas, aviso de recorte, entradas bloqueadas diferenciadas y explicación visible.
- Hojas con aviso cuando solo se muestran las primeras 5.000 filas.
- Se eliminaron reglas duplicadas de contraste en botones activos para que el texto amarillo/terracota no quede ilegible.

## 3. Imágenes

Windows nativo y visor web/Linux ofrecen:

1. Girar 90° a izquierda o derecha.
2. Reflejar horizontal y vertical de forma independiente.
3. Restablecer giro, reflejos y zoom.
4. Estado de reflejo visible; Restablecer se deshabilita cuando no hay transformación.
5. Ninguna operación guarda ni modifica el original.

En Windows se combinan las transformaciones del usuario con la orientación EXIF ya aplicada al cargar. La presentación en tamaños extremos y rotaciones con zoom requiere los casos H23–H26.

## 4. Menús y jerarquía

### Windows

La barra mantiene Fijar, Información, Abrir externo y Cerrar. Las acciones secundarias se agrupan:

- **Imagen**: giro, reflejo y restauración cuando hay imagen nativa.
- **Vista**: código, dividir, Minecraft, tema y pantalla completa según el archivo.

Abrir un menú nativo no debe cerrar la vista por pérdida de foco. Los botones usan esquinas de 7 px, borde fino y fondo papel; Abrir externo es la acción primaria tinta.

### Linux

La barra separa apertura/navegación de las acciones Vista y Abrir externo. Vista agrupa Información, Tema y Pantalla completa. Anterior/Siguiente/Volver/Información/Abrir externo se deshabilitan cuando no tienen acción válida. Los recursos de papel, tinta y línea cambian con el tema.

## 5. Tema

La configuración acepta `auto`, `claro` y `oscuro`. Las instalaciones nuevas empiezan en `auto`; las preferencias existentes claro/oscuro se conservan.

- Windows lee `AppsUseLightTheme` del usuario actual.
- Linux reconoce una indicación oscura de `GTK_THEME` cuando está disponible; si no hay evidencia, usa claro.
- `VISTIA_TEMA=claro|oscuro` permite una comprobación determinista sin cambiar la configuración.
- El ciclo es auto → contrario al tema efectivo → otro tema → auto. La interfaz muestra preferencia y tema efectivo.

No se afirma seguimiento en vivo de un cambio de tema del sistema con la aplicación abierta; al alternar o reabrir se vuelve a resolver.

## 6. Seguridad que también cambia la presentación

El aviso de HTML ahora dice expresamente «Vista estática aislada · JavaScript, formularios y red desactivados». No se oculta ese límite tras un render aparentemente completo. Las entradas de contenedor peligrosas permanecen visibles con explicación en lugar de desaparecer o fallar silenciosamente.

## 7. Archivos principales

- `PreviewWindow.xaml` / `.xaml.cs`: recursos, menús, animación, tema e imagen nativa.
- `Vistia.Linux/MainWindow.axaml` / `.cs`: recursos dinámicos, estados, menús, atajos y controles.
- `Assets/css/tintero.css`: sistema visual común, imagen, insignia, contenedores y reducción de movimiento.
- `Assets/css/media.css`, `minecraft.css`: contraste del acento.
- `Assets/app/vista.js`: transformación web, insignia y límites explicados.
- `Vistia.Core/Config.cs`: tema automático y persistencia atómica.

## 8. Revisión visual pendiente de Cami

- Texto completo en 125%, 150% y 200% de escala, ventanas mínimas y nombres largos.
- Contraste de amarillo/terracota en ambos temas y foco visible con teclado.
- Menús que no cierren Preview, botones deshabilitados y pantalla completa.
- Imagen pequeña, panorámica, vertical, HD y rotada con zoom.
- Linux con fuentes disponibles, backend WPE/WebKitGTK y escalado del escritorio.
- Reducción de movimiento y ausencia de destellos/cuadros negros al cambiar de archivo.

No se adjuntan capturas nuevas ni se declara aprobación visual.
