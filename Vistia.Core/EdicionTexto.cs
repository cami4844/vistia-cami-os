using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Vistia.Core;

/// <summary>
/// Edición acotada de texto plano, Markdown, código fuente y CSV.
/// Solo escribe archivos locales regulares previamente abiertos por Vistia:
/// nunca modifica entradas dentro de comprimidos ni binarios.
/// </summary>
public static class EdicionTexto
{
    public const int MaximoEditableBytes = 4_194_304;
    public const int MaximoCuerpoBytes = 16 * 1024 * 1024;

    /// <summary>Lista blanca por extensión, compartida con la interfaz y los comprimidos.</summary>
    public static bool EsEditableExtension(string extension)
    {
        string ext = extension.StartsWith('.') ? extension.ToLowerInvariant() : "." + extension.ToLowerInvariant();
        if (ext.Length < 2 || ext.Contains('/') || ext.Contains('\\')) return false;
        try
        {
            var (modo, _) = PreviewRouter.Clasificar("a" + ext);
            if (modo is ModoVista.Texto or ModoVista.Markdown) return true;
            return modo == ModoVista.Hoja && ext == ".csv";
        }
        catch { return false; }
    }

    /// <summary>Comprueba extensión, modo detectado, tamaño y ausencia de NUL antes de permitir editar.</summary>
    public static bool EsEditable(string ruta, ModoVista? modo = null, DeteccionPreview? deteccion = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta)) return false;
            var fi = new FileInfo(ruta);
            if (fi.Length > MaximoEditableBytes) return false;
            string ext = Path.GetExtension(ruta);
            if (!EsEditableExtension(ext)) return false;
            var det = deteccion ?? PreviewRouter.Analizar(ruta);
            bool permitido = det.Modo is ModoVista.Texto or ModoVista.Markdown ||
                             (det.Modo == ModoVista.Hoja && ext.Equals(".csv", StringComparison.OrdinalIgnoreCase));
            if (!permitido) return false;
            if (modo.HasValue && modo.Value != ModoVista.Texto && modo.Value != ModoVista.Markdown &&
                !(modo.Value == ModoVista.Hoja && ext.Equals(".csv", StringComparison.OrdinalIgnoreCase))) return false;
            if (fi.Length == 0) return true;
            byte[] buf = new byte[Math.Min(4096, (int)fi.Length)];
            using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            int leido = fs.Read(buf, 0, buf.Length);
            for (int i = 0; i < leido; i++) if (buf[i] == 0) return false;
            return true;
        }
        catch { return false; }
    }

    /// <summary>Guarda texto UTF-8 de forma atómica y devuelve el JSON de respuesta y su código HTTP.</summary>
    public static (int Codigo, string Json) Guardar(string ruta, ModoVista modo, string idInformado,
        string idEsperado, string cuerpoJson)
    {
        if (string.IsNullOrEmpty(idInformado) || !string.Equals(idInformado, idEsperado, StringComparison.Ordinal))
            return (409, "{\"ok\":false,\"mensaje\":\"El archivo cambió desde que se abrió; vuelve a abrirlo antes de guardar\"}");
        if (!File.Exists(ruta))
            return (409, "{\"ok\":false,\"mensaje\":\"El archivo ya no existe\"}");
        if (!EsEditable(ruta, modo))
            return (403, "{\"ok\":false,\"mensaje\":\"Este archivo no admite edición en Vistia\"}");

        string texto;
        try
        {
            using var doc = JsonDocument.Parse(cuerpoJson);
            var raiz = doc.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object || !raiz.TryGetProperty("texto", out var nodo) ||
                nodo.ValueKind != JsonValueKind.String)
                return (400, "{\"ok\":false,\"mensaje\":\"Cuerpo de guardado no válido\"}");
            texto = nodo.GetString() ?? "";
        }
        catch { return (400, "{\"ok\":false,\"mensaje\":\"No se pudo leer el contenido a guardar\"}"); }

        if (texto.IndexOf('\0') >= 0)
            return (400, "{\"ok\":false,\"mensaje\":\"El texto contiene caracteres no permitidos\"}");
        byte[] inicio = new byte[3];
        int cabecera;
        using (var lectorInicial = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            cabecera = lectorInicial.Read(inicio, 0, 3);
        bool bom = cabecera == 3 && inicio[0] == 0xEF && inicio[1] == 0xBB && inicio[2] == 0xBF;
        byte[] datos = Encoding.UTF8.GetBytes(texto);
        if (datos.Length + (bom ? 3 : 0) > MaximoEditableBytes)
            return (413, "{\"ok\":false,\"mensaje\":\"El texto supera el límite de 4 MB para edición\"}");

        string? directorio = Path.GetDirectoryName(Path.GetFullPath(ruta));
        if (string.IsNullOrEmpty(directorio) || !Directory.Exists(directorio))
            return (500, "{\"ok\":false,\"mensaje\":\"La carpeta del archivo no está disponible\"}");

        byte[] contenido;
        if (bom)
        {
            contenido = new byte[datos.Length + 3];
            contenido[0] = 0xEF; contenido[1] = 0xBB; contenido[2] = 0xBF;
            Buffer.BlockCopy(datos, 0, contenido, 3, datos.Length);
        }
        else contenido = datos;

        string temporal = Path.Combine(directorio, ".vistia-guardar-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var fs = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                fs.Write(contenido);
                fs.Flush(true);
            }
            string destino = Path.GetFullPath(ruta);
            bool movido = false;
            for (int intento = 0; intento < 4 && !movido; intento++)
            {
                try { File.Move(temporal, destino, overwrite: true); movido = true; }
                catch (IOException) { System.Threading.Thread.Sleep(150); }
                catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(150); }
            }
            if (!movido)
            {
                // Si otro lector mantiene un handle compartido, se escribe en el mismo
                // archivo con truncate; el temporal se borra igualmente.
                using (var fs = new FileStream(destino, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                {
                    fs.SetLength(0);
                    fs.Write(contenido);
                    fs.Flush(true);
                }
                try { File.Delete(temporal); } catch { }
            }
            string nuevoId = new ConversionMedia().IdPara(ruta);
            return (200, "{\"ok\":true,\"tam\":" + new FileInfo(ruta).Length + ",\"archivoId\":" +
                JsonEncoderEscape.Escape(nuevoId) + ",\"mensaje\":\"Guardado correctamente\"}");
        }
        catch (Exception ex)
        {
            try { if (File.Exists(temporal)) File.Delete(temporal); } catch { }
            Registro.Escribir("GUARDAR-TEXTO " + ex.Message);
            return (500, "{\"ok\":false,\"mensaje\":\"" + JsonEncoderEscape.Escape(ex.Message) + "\"}");
        }
    }

    /// <summary>Extrae una copia editable de una entrada de comprimido, sin tocar el paquete original.</summary>
    public static (int Codigo, string Json) ExtraerCopia(string rutaArchivo, string idInformado, string idEsperado,
        int indice, string nombre, string ext)
    {
        if (string.IsNullOrEmpty(idInformado) || !string.Equals(idInformado, idEsperado, StringComparison.Ordinal))
            return (409, "{\"ok\":false,\"mensaje\":\"El comprimido cambió; vuelve a abrirlo\"}");
        if (rutaArchivo == "" || !File.Exists(rutaArchivo) || indice < 0)
            return (404, "{\"ok\":false,\"mensaje\":\"El comprimido o la entrada ya no existen\"}");
        if (!EsEditableExtension(ext))
            return (403, "{\"ok\":false,\"mensaje\":\"Solo se pueden extraer copias editables de texto, Markdown, código y CSV\"}");
        if (!Contenedores.EsRutaSegura(nombre))
            return (403, "{\"ok\":false,\"mensaje\":\"Ruta de entrada no permitida\"}");

        try
        {
            byte[] datos = Contenedores.LeerEntrada(rutaArchivo, indice);
            if (datos.Length > MaximoEditableBytes)
                return (413, "{\"ok\":false,\"mensaje\":\"La entrada supera el límite de 4 MB para edición\"}");
            bool nulo = false;
            for (int i = 0; i < datos.Length; i++) if (datos[i] == 0) { nulo = true; break; }
            if (nulo) return (403, "{\"ok\":false,\"mensaje\":\"La entrada no parece texto plano\"}");

            string nombreArchivo = Path.GetFileName(nombre.Replace('\\', '/'));
            if (string.IsNullOrWhiteSpace(nombreArchivo)) nombreArchivo = "copia" + (ext.StartsWith('.') ? ext : "." + ext);
            var invalidos = Path.GetInvalidFileNameChars();
            var limpio = new StringBuilder(nombreArchivo.Length);
            foreach (char c in nombreArchivo)
                limpio.Append(c == '/' || c == '\\' || c == '\0' || invalidos.Contains(c) || c < 32 ? '_' : c);
            nombreArchivo = limpio.ToString();
            if (nombreArchivo.Length > 120) nombreArchivo = nombreArchivo.Substring(0, 120);
            string canonical = Path.GetFullPath(rutaArchivo).ToLowerInvariant();
            string sufijo = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))[..12].ToLowerInvariant();
            string carpeta = Path.Combine(Registro.CarpetaDatos, "extraidos", sufijo);
            Directory.CreateDirectory(carpeta);
            string destino = Path.Combine(carpeta, nombreArchivo);
            for (int intento = 1; File.Exists(destino) && intento < 100; intento++)
                destino = Path.Combine(carpeta, Path.GetFileNameWithoutExtension(nombreArchivo) + " (" + intento + ")" + Path.GetExtension(nombreArchivo));
            File.WriteAllBytes(destino, datos);
            Registro.Escribir("ZIP-EXTRAER " + nombre + " -> " + destino);
            return (200, "{\"ok\":true,\"ruta\":" + JsonEncoderEscape.Escape(destino) +
                ",\"nombre\":" + JsonEncoderEscape.Escape(Path.GetFileName(destino)) + "}");
        }
        catch (Exception ex)
        {
            Registro.Escribir("ZIP-EXTRAER error " + ex.Message);
            return (500, "{\"ok\":false,\"mensaje\":" + JsonEncoderEscape.Escape(ex.Message) + "}");
        }
    }

    /// <summary>Resuelve un hijo directo de la carpeta abierta sin permitir traversal ni subcarpetas.</summary>
    public static string HijoSeguro(string carpeta, string nombre)
    {
        try
        {
            if (!Directory.Exists(carpeta) || string.IsNullOrWhiteSpace(nombre) ||
                nombre.IndexOf('\0') >= 0 || nombre.Contains('/') || nombre.Contains('\\')) return "";
            string baseDir = Path.GetFullPath(carpeta);
            string destino = Path.GetFullPath(Path.Combine(baseDir, nombre));
            string prefijo = baseDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!destino.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase) || !File.Exists(destino)) return "";
            return destino;
        }
        catch { return ""; }
    }

    public static byte[] LeerLimitado(Stream origen, int limite)
    {
        using var memoria = new MemoryStream();
        byte[] buffer = new byte[64 * 1024];
        int total = 0;
        while (total <= limite)
        {
            int permitido = Math.Min(buffer.Length, limite + 1 - total);
            int leido = origen.Read(buffer, 0, permitido);
            if (leido <= 0) break;
            memoria.Write(buffer, 0, leido);
            total += leido;
        }
        return memoria.ToArray();
    }
}
