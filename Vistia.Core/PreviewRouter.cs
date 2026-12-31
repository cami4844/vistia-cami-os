using System.Text;

namespace Vistia.Core;

public enum ModoVista
{
    ImagenNativa, ImagenWeb, ImagenExtendida, Media, Pdf, Html, Texto, Markdown,
    Docx, Hoja, Presentacion, Zip, Modelo3d, Fuente, Carpeta, Tarjeta, Psd, Sqlite
}

/// <summary>Nivel que Vistia puede ofrecer; reconocer una extensión no implica renderizarla.</summary>
public enum NivelCompatibilidad
{
    PrevisualizacionCompleta, PrevisualizacionParcial, Metadatos,
    ExplorarContenedor, Texto, AperturaExterna, NoCompatible
}

public sealed record DeteccionPreview(
    ModoVista Modo, string Icono, NivelCompatibilidad Nivel,
    string Formato, string Origen, string Aviso = "");

public sealed record ProveedorPreview(
    string Nombre, IReadOnlyList<string> Extensiones, ModoVista Modo,
    string Icono, NivelCompatibilidad Nivel);

/// <summary>Clasifica por extensión y contrasta esa decisión con la firma binaria real.</summary>
public static class PreviewRouter
{
    private sealed record Definicion(ModoVista Modo, string Icono, NivelCompatibilidad Nivel, string Nombre);

    private static readonly Dictionary<string, Definicion> Extensiones = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<ProveedorPreview> Catalogo = new();

    static PreviewRouter()
    {
        Registrar("Imágenes nativas", new[] { ".png", ".jpg", ".jpeg", ".jpe", ".bmp", ".dib", ".ico", ".tif", ".tiff", ".wdp" }, ModoVista.ImagenNativa, "imagen", NivelCompatibilidad.PrevisualizacionCompleta);
        Registrar("Imágenes del navegador", new[] { ".gif", ".webp", ".svg", ".svgz" }, ModoVista.ImagenWeb, "imagen", NivelCompatibilidad.PrevisualizacionCompleta);
        Registrar("AVIF del navegador", new[] { ".avif" }, ModoVista.ImagenWeb, "imagen", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("HEIC, JPEG XL y RAW", new[]
        {
            ".heic", ".heif", ".hif", ".jxl", ".dng", ".cr2", ".cr3", ".crw", ".nef", ".nrw",
            ".arw", ".srf", ".sr2", ".orf", ".rw2", ".raf", ".pef", ".raw", ".erf", ".kdc"
        }, ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("Imágenes Magick.NET", new[]
        {
            ".jp2", ".j2k", ".jpf", ".jpx", ".j2c", ".qoi", ".tga", ".dds", ".exr", ".hdr",
            ".psb", ".xcf", ".xbm", ".xpm"
        }, ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("PostScript con Ghostscript", new[] { ".ai", ".eps", ".epsf", ".ps" }, ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("Photoshop", new[] { ".psd" }, ModoVista.Psd, "imagen", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("Audio y video", new[]
        {
            ".mp4", ".webm", ".m4v", ".mov", ".mkv", ".avi", ".wmv", ".flv", ".mpg", ".mpeg",
            ".m2v", ".ts", ".m2ts", ".mts", ".m2t", ".vob", ".3gp", ".3g2", ".divx", ".rm", ".rmvb",
            ".mp3", ".wav", ".ogg", ".oga", ".flac", ".m4a", ".aac", ".opus", ".wma", ".aiff", ".aif", ".ape"
        }, ModoVista.Media, "video", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("PDF", new[] { ".pdf" }, ModoVista.Pdf, "pdf", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("HTML estático", new[] { ".html", ".htm", ".xhtml" }, ModoVista.Html, "texto", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("Texto y código", new[]
        {
            ".txt", ".log", ".json", ".xml", ".yml", ".yaml", ".toml", ".ini", ".cfg", ".conf", ".inf",
            ".properties", ".env", ".reg", ".url", ".webmanifest", ".config", ".props", ".targets",
            ".globalconfig", ".source", ".ppd", ".ps1", ".psm1", ".bat", ".cmd", ".sh", ".bash",
            ".py", ".pyw", ".js", ".mjs", ".cjs", ".ts", ".tsx", ".jsx", ".ino", ".css", ".scss", ".less",
            ".vue", ".svelte", ".c", ".h", ".cpp", ".hpp", ".cc", ".cs", ".java", ".kt", ".kts", ".rs",
            ".go", ".rb", ".php", ".sql", ".pas", ".asm", ".s", ".vbs", ".vb", ".f90", ".m", ".r", ".jl",
            ".lua", ".pl", ".dart", ".swift", ".scala", ".fs", ".fsx", ".clj", ".groovy", ".gradle", ".cmake",
            ".mk", ".srt", ".vtt", ".ass", ".ssa", ".nfo", ".diff", ".patch", ".cuh", ".cu", ".xaml", ".razor",
            ".mcmeta", ".mcfunction", ".lang"
        }, ModoVista.Texto, "texto", NivelCompatibilidad.Texto);
        Registrar("Markdown", new[] { ".md", ".markdown", ".mdown", ".mkd" }, ModoVista.Markdown, "texto", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("Word Open XML", new[] { ".docx", ".docm", ".dotx", ".dotm" }, ModoVista.Docx, "documento", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("Hojas de cálculo", new[] { ".xlsx", ".xlsm", ".xlsb", ".xls", ".csv", ".tsv", ".tab", ".ods" }, ModoVista.Hoja, "hoja", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("PowerPoint Open XML", new[] { ".pptx", ".pptm", ".ppsx", ".ppsm", ".potx", ".potm" }, ModoVista.Presentacion, "presentacion", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("SQLite", new[] { ".db", ".sqlite", ".sqlite3", ".s3db" }, ModoVista.Sqlite, "hoja", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("ZIP y paquetes", new[]
        {
            ".zip", ".jar", ".apk", ".whl", ".vsix", ".xpi", ".cbz", ".epub", ".mcpack", ".mcaddon",
            ".mcworld", ".mctemplate", ".mrpack", ".odt", ".odp"
        }, ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor);
        Registrar("Contenedores SharpCompress", new[]
        {
            ".7z", ".rar", ".tar", ".tgz", ".gz", ".gzip", ".bz2", ".tbz", ".tbz2", ".xz", ".txz",
            ".zst", ".zstd", ".tzst", ".lz4"
        }, ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor);
        Registrar("Modelos 3D", new[] { ".glb", ".gltf", ".obj", ".stl", ".ply", ".fbx", ".3ds", ".dae", ".3mf" }, ModoVista.Modelo3d, "modelo", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("G-code de impresión 3D", new[] { ".gcode", ".gco", ".nc" }, ModoVista.Modelo3d, "modelo", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("Fuentes", new[] { ".ttf", ".otf", ".woff", ".woff2", ".ttc" }, ModoVista.Fuente, "fuente", NivelCompatibilidad.PrevisualizacionParcial);
        Registrar("Documentos sin render integrado", new[] { ".doc", ".ppt", ".rtf" }, ModoVista.Tarjeta, "documento", NivelCompatibilidad.Metadatos);
        Registrar("Formatos 3D de metadatos", new[] { ".blend", ".usd", ".usda", ".usdc", ".usdz", ".step", ".stp", ".ifc" }, ModoVista.Tarjeta, "modelo", NivelCompatibilidad.Metadatos);
        Registrar("Datos Minecraft sin visor de terreno", new[] { ".nbt", ".mca", ".mcr", ".schem", ".schematic", ".litematic" }, ModoVista.Tarjeta, "archivo", NivelCompatibilidad.Metadatos);
        Registrar("Texturas GPU sin decodificador", new[] { ".ktx", ".ktx2", ".basis", ".astc", ".pvr" }, ModoVista.Tarjeta, "imagen", NivelCompatibilidad.NoCompatible);
    }

    public static IReadOnlyList<ProveedorPreview> Proveedores => Catalogo;

    private static readonly HashSet<string> TextoDotfiles = new(StringComparer.OrdinalIgnoreCase)
        { ".gitignore", ".gitattributes", ".editorconfig", ".env", ".env.example", "Dockerfile", "Makefile", "LICENSE", "NOTICE" };

    private static void Registrar(string nombre, IEnumerable<string> extensiones, ModoVista modo, string icono, NivelCompatibilidad nivel)
    {
        string[] lista = extensiones.ToArray();
        foreach (string ext in lista) Extensiones[ext] = new Definicion(modo, icono, nivel, nombre);
        Catalogo.Add(new ProveedorPreview(nombre, lista, modo, icono, nivel));
    }

    /// <summary>Contrato histórico usado por Windows, Linux y los metadatos.</summary>
    public static (ModoVista modo, string icono) Clasificar(string ruta)
    {
        var resultado = Analizar(ruta);
        return (resultado.Modo, resultado.Icono);
    }

    public static DeteccionPreview Analizar(string ruta)
    {
        try { if (Directory.Exists(ruta)) return new(ModoVista.Carpeta, "carpeta", NivelCompatibilidad.ExplorarContenedor, "Carpeta", "Sistema de archivos"); }
        catch { }

        string ext = (Path.GetExtension(ruta) ?? "").ToLowerInvariant();
        string nombre = Path.GetFileName(ruta);
        Definicion? porExtension = null;
        if (TextoDotfiles.Contains(nombre)) porExtension = new Definicion(ModoVista.Texto, "texto", NivelCompatibilidad.Texto, "Texto");
        else if (ext.Length > 0) Extensiones.TryGetValue(ext, out porExtension);

        var firma = DetectarFirma(ruta);
        if (firma != null && (porExtension == null || PreferirFirma(porExtension, firma, ext)))
            return firma with { Origen = "Firma binaria" };

        if (porExtension != null)
        {
            string origen = firma == null ? "Extensión" : "Extensión + firma";
            string aviso = porExtension.Modo == ModoVista.ImagenExtendida
                ? "La decodificación depende de los delegados incluidos en Magick.NET y, para PostScript, de Ghostscript."
                : "";
            return new DeteccionPreview(porExtension.Modo, IconoPara(porExtension, ext), porExtension.Nivel, ext.TrimStart('.').ToUpperInvariant(), origen, aviso);
        }

        if (PareceTexto(ruta)) return new(ModoVista.Texto, "texto", NivelCompatibilidad.Texto, "Texto", "Contenido");
        return new(ModoVista.Tarjeta, "archivo", NivelCompatibilidad.Metadatos, "Binario", "Sin coincidencia", "Sin vista integrada; se muestran metadatos y apertura externa.");
    }

    private static bool PreferirFirma(Definicion extension, DeteccionPreview firma, string ext)
    {
        if (extension.Modo == firma.Modo) return false;
        // Un ZIP genérico no debe ocultar el visor especializado del paquete.
        if (firma.Modo == ModoVista.Zip && extension.Modo is ModoVista.Docx or ModoVista.Hoja or ModoVista.Presentacion or ModoVista.Modelo3d or ModoVista.Zip)
            return false;
        // DNG y varios RAW comparten contenedor TIFF con las imágenes TIFF normales.
        if (firma.Formato == "TIFF" && extension.Modo == ModoVista.ImagenExtendida) return false;
        // SheetJS sí lee libros XLS del contenedor OLE; DOC/PPT quedan en metadatos.
        if (firma.Formato == "OLE" && extension.Modo == ModoVista.Hoja) return false;
        return true;
    }

    private static string IconoPara(Definicion definicion, string ext) =>
        definicion.Modo == ModoVista.Media ? (EsAudio(ext) ? "musica" : "video") : definicion.Icono;

    /// <summary>Detección binaria independiente de la extensión; nunca ejecuta el archivo.</summary>
    public static DeteccionPreview? DetectarFirma(string ruta)
    {
        try
        {
            using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            byte[] b = new byte[560];
            int n = fs.Read(b, 0, b.Length);
            if (n < 4) return null;

            if (Coincide(b, n, 0, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)) return Firma(ModoVista.ImagenNativa, "imagen", NivelCompatibilidad.PrevisualizacionCompleta, "PNG");
            if (Coincide(b, n, 0, 0xFF, 0xD8, 0xFF)) return Firma(ModoVista.ImagenNativa, "imagen", NivelCompatibilidad.PrevisualizacionCompleta, "JPEG");
            if (Coincide(b, n, 0, (byte)'G', (byte)'I', (byte)'F', (byte)'8')) return Firma(ModoVista.ImagenWeb, "imagen", NivelCompatibilidad.PrevisualizacionCompleta, "GIF");
            if (Coincide(b, n, 0, (byte)'B', (byte)'M')) return Firma(ModoVista.ImagenNativa, "imagen", NivelCompatibilidad.PrevisualizacionCompleta, "BMP");
            if (Coincide(b, n, 0, 0x00, 0x00, 0x01, 0x00)) return Firma(ModoVista.ImagenNativa, "imagen", NivelCompatibilidad.PrevisualizacionCompleta, "ICO");
            if (Coincide(b, n, 0, (byte)'R', (byte)'I', (byte)'F', (byte)'F') && n >= 12)
            {
                string sub = Texto(b, 8, 4);
                if (sub == "WEBP") return Firma(ModoVista.ImagenWeb, "imagen", NivelCompatibilidad.PrevisualizacionCompleta, "WEBP");
                if (sub == "WAVE") return Firma(ModoVista.Media, "musica", NivelCompatibilidad.PrevisualizacionParcial, "WAV");
                if (sub == "AVI ") return Firma(ModoVista.Media, "video", NivelCompatibilidad.PrevisualizacionParcial, "AVI");
            }
            if (Coincide(b, n, 0, (byte)'I', (byte)'I', 0x2A, 0x00) || Coincide(b, n, 0, (byte)'M', (byte)'M', 0x00, 0x2A))
            {
                if (Coincide(b, n, 8, (byte)'C', (byte)'R', 0x02, 0x00)) return Firma(ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial, "CR2");
                return Firma(ModoVista.ImagenNativa, "imagen", NivelCompatibilidad.PrevisualizacionCompleta, "TIFF");
            }
            if (Coincide(b, n, 0, (byte)'8', (byte)'B', (byte)'P', (byte)'S'))
            {
                bool psb = n >= 6 && b[4] == 0 && b[5] == 2;
                return Firma(psb ? ModoVista.ImagenExtendida : ModoVista.Psd, "imagen", NivelCompatibilidad.PrevisualizacionParcial, psb ? "PSB" : "PSD");
            }
            if (Coincide(b, n, 0, (byte)'q', (byte)'o', (byte)'i', (byte)'f')) return Firma(ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial, "QOI");
            if (Coincide(b, n, 0, (byte)'D', (byte)'D', (byte)'S', (byte)' ')) return Firma(ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial, "DDS");
            if (Coincide(b, n, 0, 0x76, 0x2F, 0x31, 0x01)) return Firma(ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial, "EXR");
            if (Coincide(b, n, 0, 0x00, 0x00, 0x00, 0x0C, 0x6A, 0x50, 0x20, 0x20, 0x0D, 0x0A, 0x87, 0x0A) || Coincide(b, n, 0, 0xFF, 0x4F, 0xFF, 0x51))
                return Firma(ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial, "JPEG 2000");
            if (Coincide(b, n, 0, 0xFF, 0x0A) || Coincide(b, n, 0, 0x00, 0x00, 0x00, 0x0C, 0x4A, 0x58, 0x4C, 0x20, 0x0D, 0x0A, 0x87, 0x0A))
                return Firma(ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial, "JPEG XL");
            if (n >= 12 && Texto(b, 4, 4) == "ftyp") return ClasificarFtyp(b, n);

            if (Coincide(b, n, 0, (byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-')) return Firma(ModoVista.Pdf, "pdf", NivelCompatibilidad.PrevisualizacionParcial, "PDF");
            if (Coincide(b, n, 0, (byte)'%', (byte)'!', (byte)'P', (byte)'S')) return Firma(ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial, "PostScript");
            if (Coincide(b, n, 0, (byte)'P', (byte)'K') && (b[2] == 3 || b[2] == 5 || b[2] == 7) && (b[3] == 4 || b[3] == 6 || b[3] == 8))
                return Firma(ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor, "ZIP");
            if (Coincide(b, n, 0, 0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C)) return Firma(ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor, "7Z");
            if (Coincide(b, n, 0, (byte)'R', (byte)'a', (byte)'r', (byte)'!', 0x1A, 0x07)) return Firma(ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor, "RAR");
            if (Coincide(b, n, 0, 0x1F, 0x8B)) return Firma(ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor, "GZIP");
            if (Coincide(b, n, 0, (byte)'B', (byte)'Z', (byte)'h')) return Firma(ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor, "BZIP2");
            if (Coincide(b, n, 0, 0xFD, 0x37, 0x7A, 0x58, 0x5A, 0x00)) return Firma(ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor, "XZ");
            if (Coincide(b, n, 0, 0x28, 0xB5, 0x2F, 0xFD)) return Firma(ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor, "Zstandard");
            if (Coincide(b, n, 0, 0x04, 0x22, 0x4D, 0x18)) return Firma(ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor, "LZ4");
            if (n >= 262 && (Texto(b, 257, 5) == "ustar")) return Firma(ModoVista.Zip, "comprimido", NivelCompatibilidad.ExplorarContenedor, "TAR");

            if (n >= 16 && Texto(b, 0, 15) == "SQLite format 3") return Firma(ModoVista.Sqlite, "hoja", NivelCompatibilidad.PrevisualizacionParcial, "SQLite");
            if (Coincide(b, n, 0, 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1)) return Firma(ModoVista.Tarjeta, "documento", NivelCompatibilidad.Metadatos, "OLE");
            if (Coincide(b, n, 0, (byte)'g', (byte)'l', (byte)'T', (byte)'F')) return Firma(ModoVista.Modelo3d, "modelo", NivelCompatibilidad.PrevisualizacionParcial, "GLB");
            if (Coincide(b, n, 0, (byte)'p', (byte)'l', (byte)'y', 0x0A) || Coincide(b, n, 0, (byte)'p', (byte)'l', (byte)'y', 0x0D)) return Firma(ModoVista.Modelo3d, "modelo", NivelCompatibilidad.PrevisualizacionParcial, "PLY");
            if (Coincide(b, n, 0, 0x00, 0x01, 0x00, 0x00) || Coincide(b, n, 0, (byte)'t', (byte)'r', (byte)'u', (byte)'e')) return Firma(ModoVista.Fuente, "fuente", NivelCompatibilidad.PrevisualizacionParcial, "TTF");
            if (Coincide(b, n, 0, (byte)'O', (byte)'T', (byte)'T', (byte)'O')) return Firma(ModoVista.Fuente, "fuente", NivelCompatibilidad.PrevisualizacionParcial, "OTF");
            if (Coincide(b, n, 0, (byte)'w', (byte)'O', (byte)'F', (byte)'F')) return Firma(ModoVista.Fuente, "fuente", NivelCompatibilidad.PrevisualizacionParcial, "WOFF");
            if (Coincide(b, n, 0, (byte)'w', (byte)'O', (byte)'F', (byte)'2')) return Firma(ModoVista.Fuente, "fuente", NivelCompatibilidad.PrevisualizacionParcial, "WOFF2");
            if (Coincide(b, n, 0, (byte)'t', (byte)'t', (byte)'c', (byte)'f')) return Firma(ModoVista.Fuente, "fuente", NivelCompatibilidad.PrevisualizacionParcial, "TTC");
            if (Coincide(b, n, 0, (byte)'I', (byte)'D', (byte)'3')) return Firma(ModoVista.Media, "musica", NivelCompatibilidad.PrevisualizacionParcial, "MP3");
            if (Coincide(b, n, 0, (byte)'f', (byte)'L', (byte)'a', (byte)'C')) return Firma(ModoVista.Media, "musica", NivelCompatibilidad.PrevisualizacionParcial, "FLAC");
            if (Coincide(b, n, 0, (byte)'O', (byte)'g', (byte)'g', (byte)'S')) return Firma(ModoVista.Media, "musica", NivelCompatibilidad.PrevisualizacionParcial, "Ogg");
            if (Coincide(b, n, 0, 0x1A, 0x45, 0xDF, 0xA3)) return Firma(ModoVista.Media, "video", NivelCompatibilidad.PrevisualizacionParcial, "Matroska/WebM");
            if (Coincide(b, n, 0, 0xAB, (byte)'K', (byte)'T', (byte)'X') || Coincide(b, n, 0, 0xBB, 0x31, 0x32, 0x30) || Coincide(b, n, 0, (byte)'s', (byte)'B', (byte)'a', (byte)'s'))
                return Firma(ModoVista.Tarjeta, "imagen", NivelCompatibilidad.NoCompatible, "Textura GPU", "Sin decodificador integrado; solo metadatos y apertura externa.");
            if (Coincide(b, n, 0, 0x7F, (byte)'E', (byte)'L', (byte)'F') || Coincide(b, n, 0, (byte)'M', (byte)'Z'))
                return Firma(ModoVista.Tarjeta, "archivo", NivelCompatibilidad.Metadatos, "Ejecutable", "Vistia no ejecuta el contenido previsualizado.");
        }
        catch { }
        return null;
    }

    private static DeteccionPreview ClasificarFtyp(byte[] b, int n)
    {
        var marcas = new List<string> { Texto(b, 8, 4) };
        for (int i = 16; i + 4 <= Math.Min(n, 80); i += 4) marcas.Add(Texto(b, i, 4));
        bool Tiene(params string[] valores) => marcas.Any(m => valores.Contains(m, StringComparer.OrdinalIgnoreCase));
        if (Tiene("avif", "avis")) return Firma(ModoVista.ImagenWeb, "imagen", NivelCompatibilidad.PrevisualizacionParcial, "AVIF");
        if (Tiene("heic", "heix", "hevc", "hevx", "heim", "heis", "hevm", "hevs", "mif1", "msf1"))
            return Firma(ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial, "HEIC/HEIF");
        if (Tiene("crx ")) return Firma(ModoVista.ImagenExtendida, "imagen", NivelCompatibilidad.PrevisualizacionParcial, "Canon CR3");
        if (Tiene("M4A ", "M4B ", "M4P ")) return Firma(ModoVista.Media, "musica", NivelCompatibilidad.PrevisualizacionParcial, "Audio MP4");
        if (Tiene("qt  ")) return Firma(ModoVista.Media, "video", NivelCompatibilidad.PrevisualizacionParcial, "QuickTime");
        return Firma(ModoVista.Media, "video", NivelCompatibilidad.PrevisualizacionParcial, "Video ISO-BMFF");
    }

    private static DeteccionPreview Firma(ModoVista modo, string icono, NivelCompatibilidad nivel, string formato, string aviso = "") =>
        new(modo, icono, nivel, formato, "Firma binaria", aviso);

    private static bool Coincide(byte[] datos, int leidos, int inicio, params byte[] firma)
    {
        if (inicio < 0 || leidos < inicio + firma.Length) return false;
        for (int i = 0; i < firma.Length; i++) if (datos[inicio + i] != firma[i]) return false;
        return true;
    }

    private static string Texto(byte[] datos, int inicio, int cantidad) =>
        inicio + cantidad <= datos.Length ? Encoding.ASCII.GetString(datos, inicio, cantidad) : "";

    public static string NivelTexto(NivelCompatibilidad nivel) => nivel switch
    {
        NivelCompatibilidad.PrevisualizacionCompleta => "Previsualización completa",
        NivelCompatibilidad.PrevisualizacionParcial => "Previsualización parcial",
        NivelCompatibilidad.Metadatos => "Metadatos",
        NivelCompatibilidad.ExplorarContenedor => "Explorar contenedor",
        NivelCompatibilidad.Texto => "Texto",
        NivelCompatibilidad.AperturaExterna => "Apertura externa",
        _ => "No compatible"
    };

    public static string NivelClave(NivelCompatibilidad nivel) => nivel switch
    {
        NivelCompatibilidad.PrevisualizacionCompleta => "completa",
        NivelCompatibilidad.PrevisualizacionParcial => "parcial",
        NivelCompatibilidad.Metadatos => "metadatos",
        NivelCompatibilidad.ExplorarContenedor => "contenedor",
        NivelCompatibilidad.Texto => "texto",
        NivelCompatibilidad.AperturaExterna => "externa",
        _ => "no-compatible"
    };

    public static bool PareceTexto(string ruta)
    {
        try
        {
            var fi = new FileInfo(ruta);
            if (!fi.Exists || fi.Length == 0 || fi.Length > 4_000_000) return false;
            byte[] buf = new byte[Math.Min(4096, (int)fi.Length)];
            using var fs = fi.OpenRead();
            int leido = fs.Read(buf, 0, buf.Length);
            int raros = 0;
            for (int i = 0; i < leido; i++)
            {
                byte b = buf[i];
                if (b == 0) return false;
                if (b < 9 || (b > 13 && b < 32)) raros++;
            }
            return raros * 20 < leido;
        }
        catch { return false; }
    }

    public static bool EsAudio(string ext) => ext.TrimStart('.').ToLowerInvariant() is
        "mp3" or "wav" or "ogg" or "oga" or "flac" or "m4a" or "aac" or "opus" or "wma" or "aiff" or "aif" or "ape";

    public static string Icono3dExt(string ext) => ext.TrimStart('.');
}
