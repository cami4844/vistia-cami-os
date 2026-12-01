# Vistia 1.0.7

Versión definitiva de **Vistia · Powered by Cami-OS**.

## Instalación fácil

**Descarga recomendada:** `Vistia-1.0.7-Setup.exe`.

Instalador con asistente, accesos directos y todos los recursos incluidos. Se instala en Programas del usuario y descarga .NET Desktop Runtime o WebView2 solo si faltan. No requiere descomprimir ni copiar archivos manualmente. El ZIP se conserva solo para usuarios técnicos.

SHA-256 del instalador: `229DF80E6CEB36C29A2EEC04F739344761E25E83B7A08CB91918955038ED118F`.

## Correcciones

- Espacio+V activa y desactiva una sola vez, incluso con un botón enfocado.
- Espacio simple actúa al soltar para no competir con la combinación.
- Se protegen texto, IME, pausa, autorrepetición y eventos inyectados.
- Una selección vacía ya no abre la carpeta actual ni una ruta anterior.
- El escritorio abre el icono realmente seleccionado.
- UI Automation se intenta antes que COM; Shell queda como fallback limitado.
- Las aperturas rápidas conservan la ruta y la secuencia correctas.
- Alt+F4 y los fallos de WebView2 liberan la instancia para recrearla.
- Fondo sólido, carga visible y errores honestos en el visor.
- El estado lento responde 202 sin bloquear el hilo visual.
- Los enlaces externos ya no sustituyen el visor local.
- Las imágenes web confirman carga o muestran error.

## Conservado de 1.0.2–1.0.4

- Skinview3d oficial 3.4.2, brillo global 1.8 y luz de cámara 0.85.
- XBM/XPM, TAB, configuraciones, dotfiles y detección por firma.
- SQLite en solo lectura con tablas y páginas de 100.
- Reproductor, conversión, documentos, 3D, Minecraft y comprimidos.

## Verificación técnica

- .NET SDK 10.0.404 y runtime 10.0.15, canal LTS activo.
- WebView2 1.0.4370.26, última estable consultada en NuGet.
- Compilación/publicación Release: 0 errores y 0 advertencias.
- JavaScript propio validado con `node --check`.
- Assets publicados idénticos a las fuentes.
- Ejecutable: 4.101.914 bytes, FileVersion 1.0.7.0.
- SHA-256: `49B1B1D260A12BEF0A7BB9A1B3202D6E09A9628CD6A87462F53F89C7D0C412CB`.

La validación funcional y visual final corresponde a Cami. Los casos de aceptación
están en `CASOS_VISTIA.md`, incluidos A32–A34 y F33–F37.
