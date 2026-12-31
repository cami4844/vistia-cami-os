using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Vistia.Core.Minecraft;

namespace Vistia.Core;

/// <summary>Construye el contrato JSON compartido por WebView2 y NativeWebView.</summary>
public sealed class GeneradorEstado
{
    private readonly ConversionMedia _media;

    public GeneradorEstado(ConversionMedia media) => _media = media;

    public string Generar(string ruta, ModoVista modo, string tema, bool autogiro,
        bool volverCarpeta = false, Action<int, string>? registrarMiniatura = null)
    {
        string json = GenerarBase(ruta, modo, tema, autogiro, volverCarpeta, registrarMiniatura);
        try
        {
            var deteccion = PreviewRouter.Analizar(ruta);
            int cierre = json.LastIndexOf('}');
            if (cierre < 0) return json;
            long tamaño = File.Exists(ruta) ? new FileInfo(ruta).Length : 0;
            // La carpeta ya emite su propio volverCarpeta; el resto de modos lo
            // hereda cuando se abren desde el explorador de carpetas de Vistia.
            string volver = volverCarpeta && modo != ModoVista.Carpeta ? ",\"volverCarpeta\":true" : "";
            bool editable = EdicionTexto.EsEditable(ruta, modo, deteccion);
            string extra = volver + ",\"tam\":" + tamaño +
                ",\"editable\":" + (editable ? "true" : "false") +
                ",\"nivel\":" + JsonEncoderEscape.Escape(PreviewRouter.NivelClave(deteccion.Nivel)) +
                ",\"nivelTexto\":" + JsonEncoderEscape.Escape(PreviewRouter.NivelTexto(deteccion.Nivel)) +
                ",\"formatoDetectado\":" + JsonEncoderEscape.Escape(deteccion.Formato) +
                ",\"deteccion\":" + JsonEncoderEscape.Escape(deteccion.Origen);
            if (!editable && File.Exists(ruta) && EdicionTexto.EsEditableExtension(Path.GetExtension(ruta)) &&
                tamaño > EdicionTexto.MaximoEditableBytes)
                extra += ",\"edicionAviso\":\"Archivo mayor que 4 MB: solo lectura para proteger el original\"";
            if (modo == ModoVista.Modelo3d)
            {
                string ext3d = Path.GetExtension(ruta).TrimStart('.').ToLowerInvariant();
                string? meta3d = ext3d is "gcode" or "gco" or "nc"
                    ? Convertidor3d.MetadatosGcode(ruta)
                    : Convertidor3d.Metadatos(ruta, ext3d);
                if (meta3d != null) extra += ",\"meta3d\":" + meta3d;
            }
            if (!string.IsNullOrWhiteSpace(deteccion.Aviso)) extra += ",\"avisoCompatibilidad\":" + JsonEncoderEscape.Escape(deteccion.Aviso);
            return json.Substring(0, cierre) + extra + json.Substring(cierre);
        }
        catch { return json; }
    }

    private string GenerarBase(string ruta, ModoVista modo, string tema, bool autogiro,
        bool volverCarpeta = false, Action<int, string>? registrarMiniatura = null)
    {
        string tipo = Path.GetExtension(ruta).TrimStart('.').ToLowerInvariant();
        string nombre = Path.GetFileName(ruta);
        static string Esc(string? s) => JsonEncoderEscape.Escape(s);

        if (modo == ModoVista.Carpeta)
        {
            var items = new List<string>();
            int thumbIdx = 0;
            try
            {
                var entradas = new DirectoryInfo(ruta).EnumerateFileSystemInfos().Take(400)
                    .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
                foreach (var info in entradas)
                {
                    bool esCarpeta = info is DirectoryInfo;
                    string ext = esCarpeta ? "" : Path.GetExtension(info.Name).TrimStart('.').ToLowerInvariant();
                    string categoria = esCarpeta ? "carpeta" : Categoria(ext);
                    string mini = "";
                    if (registrarMiniatura != null && !esCarpeta && Categoria(ext) == "imagen" && thumbIdx < 60)
                    {
                        registrarMiniatura(thumbIdx, info.FullName);
                        mini = $"/thumb/{thumbIdx}";
                        thumbIdx++;
                    }
                    long peso = esCarpeta ? 0 : (info as FileInfo)?.Length ?? 0;
                    items.Add($"{{\"n\":{Esc(info.Name)},\"cat\":\"{categoria}\",\"m\":{(esCarpeta ? "1" : "0")},\"t\":\"{mini}\",\"tam\":{peso},\"ext\":{Esc(ext)}}}");
                }
            }
            catch (Exception ex) { Registro.Escribir("CARPETA JSON " + ex.Message); }
            return $"{{\"modo\":\"carpeta\",\"tema\":\"{tema}\",\"autogiro\":{(autogiro ? "true" : "false")},\"volverCarpeta\":{(volverCarpeta ? "true" : "false")},\"nombre\":{Esc(nombre)},\"items\":[{string.Join(",", items)}]}}";
        }

        if (modo == ModoVista.Zip)
        {
            var filas = new List<string>();
            try
            {
                var listado = Contenedores.Listar(ruta);
                var explicitas = new HashSet<string>(listado.Filas.Select(e => e.Nombre), StringComparer.OrdinalIgnoreCase);
                var inferidas = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var ent in listado.Filas)
                {
                    string normal = ent.Nombre.Replace('\\', '/');
                    for (int c = 0; c < normal.Length; c++)
                        if (normal[c] == '/') inferidas.Add(normal.Substring(0, c + 1));
                }
                foreach (var carpeta in inferidas.Take(300))
                {
                    if (explicitas.Contains(carpeta)) continue;
                    filas.Add($"{{\"m\":1,\"e\":\"\",\"n\":{Esc(carpeta)},\"t\":0,\"c\":0,\"s\":1}}");
                }
                foreach (var ent in listado.Filas)
                {
                    string extInterna = Path.GetExtension(ent.Nombre).TrimStart('.').ToLowerInvariant();
                    string aviso = ent.Aviso;
                    if (aviso.Length == 0 && Contenedores.RatioExcedido(ent.Tamaño, ent.Comprimido)) aviso = "Razón de descompresión mayor que 200:1; apertura bloqueada";
                    filas.Add($"{{\"i\":{ent.Indice},\"m\":{(ent.EsCarpeta ? "1" : "0")},\"e\":{Esc(extInterna)},\"n\":{Esc(ent.Nombre)},\"t\":{ent.Tamaño},\"c\":{ent.Comprimido},\"s\":{(ent.Segura ? "1" : "0")},\"a\":{Esc(aviso)}}}");
                }
                int omitidas = Math.Max(0, listado.Total - listado.Filas.Count);
                string mcJson = Contenedores.EsZip(ruta) ? MinecraftPackageReader.LeerComoJson(ruta, tipo) : "";
                return $"{{\"modo\":\"zip\",\"tema\":\"{tema}\",\"nombre\":{Esc(nombre)},\"total\":{listado.Total},\"totalParcial\":{(listado.TotalParcial ? "true" : "false")},\"omitidas\":{omitidas},\"inseguras\":{listado.Inseguras},\"des\":{listado.Descomprimido},\"com\":{listado.Comprimido},\"limiteEntrada\":{Contenedores.MaximoEntradaBytes},\"filas\":[{string.Join(",", filas)}]{mcJson}}}";
            }
            catch (Exception ex)
            {
                return $"{{\"modo\":\"zip\",\"tema\":\"{tema}\",\"nombre\":{Esc(nombre)},\"error\":{Esc(ex.Message)}}}";
            }
        }

        if (modo == ModoVista.ImagenExtendida)
        {
            if (tipo == "ai" && ImagenesAvanzadas.EsPdfCompatible(ruta))
                return $"{{\"modo\":\"pdf\",\"tema\":\"{tema}\",\"nombre\":{Esc(nombre)},\"ext\":\"ai\"}}";
            var imagen = ImagenesAvanzadas.Convertir(ruta);
            string src = "/image-cache/" + Path.GetFileName(imagen.RutaPng);
            return $"{{\"modo\":\"imagenweb\",\"tema\":\"{tema}\",\"nombre\":{Esc(nombre)},\"ext\":\"{tipo}\",\"src\":\"{src}\",\"ancho\":{imagen.AnchoOriginal},\"alto\":{imagen.AltoOriginal},\"fotogramas\":{imagen.Fotogramas},\"formatoOriginal\":{Esc(imagen.FormatoOriginal)}}}";
        }

        if (modo == ModoVista.Sqlite)
            return SqliteReader.Resumen(ruta, tema, nombre, tipo);

        if (modo == ModoVista.Tarjeta)
        {
            var fi = new FileInfo(ruta);
            return $"{{\"modo\":\"tarjeta\",\"tema\":\"{tema}\",\"nombre\":{Esc(nombre)},\"ext\":\"{tipo}\",\"tam\":{fi.Length},\"cat\":\"{Categoria(tipo)}\",\"modif\":\"{fi.LastWriteTime:yyyy-MM-dd HH:mm}\"}}";
        }

        if (modo == ModoVista.Docx)
        {
            var parrafos = LeerTextoOpenXml(ruta, "word/document.xml", "w:p", "w:t", 4000);
            if (parrafos.Count > 0)
                return $"{{\"modo\":\"docx\",\"tema\":\"{tema}\",\"nombre\":{Esc(nombre)},\"ext\":\"{tipo}\",\"textoDocx\":[{string.Join(",", parrafos.Select(Esc))}]}}";
        }

        if (modo == ModoVista.Presentacion)
        {
            var laminas = new List<string>();
            try
            {
                using var zip = ZipFile.OpenRead(ruta);
                var slides = zip.Entries.Where(e => e.FullName.StartsWith("ppt/slides/slide", StringComparison.OrdinalIgnoreCase) && e.FullName.EndsWith(".xml"))
                    .OrderBy(e => NumeroLamina(e.FullName)).Take(300);
                int numero = 0;
                foreach (var entrada in slides)
                {
                    numero++;
                    string xml;
                    using (var flujo = entrada.Open())
                    using (var lector = new StreamReader(LeerLimitado(flujo, 2 * 1024 * 1024), Encoding.UTF8)) xml = lector.ReadToEnd();
                    var texto = string.Join(' ', Regex.Matches(xml, "<a:t>(.*?)</a:t>", RegexOptions.Singleline)
                        .Cast<Match>().Select(m => m.Groups[1].Value)).Trim();
                    if (texto.Length == 0) texto = "(lámina vacía)";
                    laminas.Add($"{{\"n\":{numero},\"t\":{Esc(texto)}}}");
                }
            }
            catch (Exception ex) { Registro.Escribir("PPTX JSON " + ex.Message); }
            if (laminas.Count > 0)
                return $"{{\"modo\":\"presentacion\",\"tema\":\"{tema}\",\"nombre\":{Esc(nombre)},\"ext\":\"{tipo}\",\"laminas\":[{string.Join(",", laminas)}]}}";
        }

        string flagGlb = tipo is "stl" or "obj" or "ply" ? ",\"glb\":1" : "";
        string datosMedia = modo == ModoVista.Media
            ? ",\"mediaId\":\"" + _media.IdPara(ruta) + "\",\"preparar\":" + (NecesitaPreparacion(tipo) ? "true" : "false")
            : "";
        return $"{{\"modo\":\"{modo.ToString().ToLowerInvariant()}\",\"tema\":\"{tema}\",\"autogiro\":{(autogiro ? "true" : "false")},\"nombre\":{Esc(nombre)},\"ext\":\"{tipo}\"{flagGlb}{datosMedia}}}";
    }

    private static List<string> LeerTextoOpenXml(string ruta, string entradaRequerida, string elementoParrafo, string elementoTexto, int limite)
    {
        var parrafos = new List<string>();
        try
        {
            using var zip = ZipFile.OpenRead(ruta);
            var entrada = zip.GetEntry(entradaRequerida);
            if (entrada == null) return parrafos;
            if (entrada.Length > 32 * 1024 * 1024) return parrafos;
            string xml;
            using (var flujo = entrada.Open())
            using (var sr = new StreamReader(LeerLimitado(flujo, 8 * 1024 * 1024), Encoding.UTF8)) xml = sr.ReadToEnd();
            foreach (Match m in Regex.Matches(xml, "<" + elementoParrafo + "[ >].*?</" + elementoParrafo + ">", RegexOptions.Singleline))
            {
                var sb = new StringBuilder();
                foreach (Match t in Regex.Matches(m.Value, "<" + elementoTexto + "[^>]*>(.*?)</" + elementoTexto + ">", RegexOptions.Singleline))
                    sb.Append(t.Groups[1].Value);
                string texto = sb.ToString().Trim();
                if (texto.Length > 0 && parrafos.Count < limite) parrafos.Add(texto);
            }
        }
        catch (Exception ex) { Registro.Escribir("OPENXML JSON " + ex.Message); }
        return parrafos;
    }

    /// <summary>Copia como máximo maxBytes reales, sin confiar en el tamaño declarado del ZIP.</summary>
    private static MemoryStream LeerLimitado(Stream origen, int maxBytes)
    {
        var memoria = new MemoryStream();
        var buffer = new byte[81920];
        int restante = maxBytes;
        while (restante > 0)
        {
            int leido = origen.Read(buffer, 0, Math.Min(buffer.Length, restante));
            if (leido <= 0) break;
            memoria.Write(buffer, 0, leido);
            restante -= leido;
        }
        memoria.Position = 0;
        return memoria;
    }

    private static int NumeroLamina(string ruta)
    {
        var match = Regex.Match(ruta, @"slide(\d+)\.xml$");
        return int.TryParse(match.Groups[1].Value, out int numero) ? numero : 0;
    }

    public static string Categoria(string ext)
    {
        ext = ext.TrimStart('.').ToLowerInvariant();
        if (ext.Length == 0) return "archivo";
        var (_, icono) = PreviewRouter.Clasificar("a." + ext);
        return icono;
    }

    public static bool NecesitaPreparacion(string ext) => ext is
        "mkv" or "avi" or "wmv" or "flv" or "mpg" or "mpeg" or "m2v" or "ts" or "m2ts" or "mts" or "m2t" or "vob"
        or "3gp" or "3g2" or "divx" or "rm" or "rmvb" or "wma" or "aiff" or "aif" or "ape";
}
