using System.IO.Compression;
using SharpCompress.Readers;

namespace Vistia.Core;

/// <summary>Lectura de contenedores en memoria, sin extraer archivos ni seguir rutas de entrada.</summary>
public static class Contenedores
{
    public const int MaximoFilasVisibles = 1500;
    public const int MaximoEntradasExaminadas = 10_000;
    public const long MaximoEntradaBytes = 64L * 1024 * 1024;
    public const double RatioMaximo = 200.0;

    public sealed record Entrada(
        int Indice, string Nombre, bool EsCarpeta, long Tamaño,
        long Comprimido, bool Segura, string Aviso = "");

    public sealed record Listado(
        IReadOnlyList<Entrada> Filas, int Total, long Descomprimido,
        long Comprimido, bool TotalParcial, int Inseguras);

    private static readonly HashSet<string> ExtensionesZip = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".jar", ".apk", ".whl", ".vsix", ".xpi", ".cbz", ".epub", ".mcpack", ".mcaddon",
        ".mcworld", ".mctemplate", ".mrpack", ".odt", ".odp", ".docx", ".docm", ".dotx", ".dotm",
        ".xlsx", ".xlsm", ".pptx", ".pptm", ".ppsx", ".ppsm", ".potx", ".potm", ".3mf"
    };

    public static bool EsZip(string ruta)
    {
        string ext = Path.GetExtension(ruta);
        if (ExtensionesZip.Contains(ext)) return true;
        try { return PreviewRouter.DetectarFirma(ruta)?.Formato == "ZIP"; }
        catch { return false; }
    }

    public static Listado Listar(string ruta)
    {
        var filas = new List<Entrada>();
        long descomprimido = 0, comprimido = 0;
        int total = 0, inseguras = 0;
        bool totalParcial = false;

        if (EsZip(ruta))
        {
            using var zip = ZipFile.OpenRead(ruta);
            total = zip.Entries.Count;
            for (int i = 0; i < zip.Entries.Count; i++)
            {
                var entrada = zip.Entries[i];
                string nombre = entrada.FullName;
                bool carpeta = nombre.EndsWith('/') || nombre.EndsWith('\\');
                bool segura = carpeta || EsRutaSegura(nombre);
                if (!segura) inseguras++;
                if (!carpeta && i < MaximoEntradasExaminadas)
                {
                    descomprimido = SumarLimitado(descomprimido, entrada.Length);
                    comprimido = SumarLimitado(comprimido, entrada.CompressedLength);
                }
                if (filas.Count < MaximoFilasVisibles)
                    filas.Add(new Entrada(i, nombre, carpeta, entrada.Length, entrada.CompressedLength, segura,
                        segura ? "" : "Ruta insegura: no se abre desde Vistia"));
            }
            return new Listado(filas, total, descomprimido, comprimido, total > MaximoEntradasExaminadas, inseguras);
        }

        using (var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var reader = ReaderFactory.Open(fs))
        {
            int indice = -1;
            while (indice + 1 < MaximoEntradasExaminadas && reader.MoveToNextEntry())
            {
                indice++;
                total++;
                string nombre = reader.Entry.Key ?? "";
                if (nombre.Length == 0) nombre = NombreParaFlujo(ruta);
                bool carpeta = reader.Entry.IsDirectory || nombre.EndsWith('/') || nombre.EndsWith('\\');
                bool segura = carpeta || EsRutaSegura(nombre);
                if (!segura) inseguras++;
                long tamaño = Math.Max(0, reader.Entry.Size);
                long comp = Math.Max(0, reader.Entry.CompressedSize);
                if (!carpeta)
                {
                    descomprimido = SumarLimitado(descomprimido, tamaño);
                    comprimido = SumarLimitado(comprimido, comp);
                }
                if (filas.Count < MaximoFilasVisibles)
                    filas.Add(new Entrada(indice, nombre, carpeta, tamaño, comp, segura,
                        segura ? "" : "Ruta insegura: no se abre desde Vistia"));
            }
            if (indice + 1 >= MaximoEntradasExaminadas && reader.MoveToNextEntry()) totalParcial = true;
        }
        return new Listado(filas, total, descomprimido, comprimido, totalParcial, inseguras);
    }

    /// <summary>Lista únicamente los hijos directos de una carpeta interna de un ZIP, con índices reales.</summary>
    public static string ListarCarpetaZipJson(string ruta, string carpeta)
    {
        string prefijo = NormalizarCarpeta(carpeta);
        static string Esc(string? s) => JsonEncoderEscape.Escape(s);
        using var zip = ZipFile.OpenRead(ruta);
        var subcarpetas = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var filas = new List<Entrada>();
        int examinadas = 0, inseguras = 0;
        for (int i = 0; i < zip.Entries.Count && examinadas < MaximoEntradasExaminadas; i++)
        {
            examinadas++;
            var entrada = zip.Entries[i];
            string normal = entrada.FullName.Replace('\\', '/');
            bool segura = EsRutaSegura(entrada.FullName);
            if (prefijo.Length > 0 && !normal.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase)) continue;
            if (!segura) inseguras++;
            string resto = prefijo.Length > 0 ? normal.Substring(prefijo.Length) : normal;
            if (resto.Length == 0) continue;
            int barra = resto.IndexOf('/');
            if (barra >= 0)
            {
                string seg = resto.Substring(0, barra);
                if (seg.Length > 0 && EsRutaSegura(seg)) subcarpetas.Add(seg);
                continue;
            }
            bool esCarpeta = entrada.FullName.EndsWith('/') || entrada.FullName.EndsWith('\\');
            if (esCarpeta)
            {
                if (EsRutaSegura(resto)) subcarpetas.Add(resto);
                continue;
            }
            string aviso = segura ? "" : "Ruta insegura: no se abre desde Vistia";
            if (aviso.Length == 0 && RatioExcedido(entrada.Length, entrada.CompressedLength))
                aviso = "Razón de descompresión mayor que 200:1; apertura bloqueada";
            filas.Add(new Entrada(i, resto, false, entrada.Length, entrada.CompressedLength, segura, aviso));
        }
        bool parcial = examinadas >= MaximoEntradasExaminadas && zip.Entries.Count > examinadas;
        var jsonCarpetas = subcarpetas.Select(s => "{\"n\":" + Esc(s) + ",\"r\":" + Esc(prefijo + s + "/") + "}");
        var jsonFilas = filas.Select(f => "{\"i\":" + f.Indice + ",\"m\":0,\"e\":" +
            Esc(Path.GetExtension(f.Nombre).TrimStart('.').ToLowerInvariant()) + ",\"n\":" + Esc(f.Nombre) +
            ",\"t\":" + f.Tamaño + ",\"c\":" + f.Comprimido + ",\"s\":" + (f.Segura ? "1" : "0") +
            ",\"a\":" + Esc(f.Aviso) + "}");
        return "{\"carpeta\":" + Esc(prefijo) + ",\"total\":" + filas.Count + ",\"parcial\":" +
            (parcial ? "true" : "false") + ",\"inseguras\":" + inseguras + ",\"subcarpetas\":[" +
            string.Join(",", jsonCarpetas) + "],\"filas\":[" + string.Join(",", jsonFilas) + "]}";
    }

    private static string NormalizarCarpeta(string? carpeta)
    {
        string n = (carpeta ?? "").Replace('\\', '/').Trim();
        if (n.Length == 0) return "";
        while (n.StartsWith("/", StringComparison.Ordinal)) n = n.Substring(1);
        if (n.IndexOf('\0') >= 0 || !EsRutaSegura(n))
            throw new InvalidDataException("Ruta de carpeta no permitida");
        return n.EndsWith("/", StringComparison.Ordinal) ? n : n + "/";
    }

    public static byte[] LeerEntrada(string ruta, int indice)
    {
        if (indice < 0) throw new ArgumentOutOfRangeException(nameof(indice));
        return EsZip(ruta) ? LeerZip(ruta, indice) : LeerSharpCompress(ruta, indice);
    }

    private static byte[] LeerZip(string ruta, int indice)
    {
        using var zip = ZipFile.OpenRead(ruta);
        if (indice >= zip.Entries.Count) throw new FileNotFoundException("La entrada ya no existe en el contenedor");
        var entrada = zip.Entries[indice];
        ValidarEntrada(entrada.FullName, entrada.Length, entrada.CompressedLength, entrada.FullName.EndsWith('/'));
        using var flujo = entrada.Open();
        return CopiarLimitado(flujo, MaximoEntradaBytes);
    }

    private static byte[] LeerSharpCompress(string ruta, int indice)
    {
        using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = ReaderFactory.Open(fs);
        int actual = -1;
        while (actual + 1 < MaximoEntradasExaminadas && reader.MoveToNextEntry())
        {
            actual++;
            if (actual != indice) continue;
            string nombre = reader.Entry.Key ?? NombreParaFlujo(ruta);
            ValidarEntrada(nombre, reader.Entry.Size, reader.Entry.CompressedSize, reader.Entry.IsDirectory);
            using var flujo = reader.OpenEntryStream();
            return CopiarLimitado(flujo, MaximoEntradaBytes);
        }
        throw new FileNotFoundException("La entrada no existe o supera el límite de exploración");
    }

    private static void ValidarEntrada(string nombre, long tamaño, long comprimido, bool carpeta)
    {
        if (carpeta) throw new InvalidDataException("Las carpetas no tienen contenido para previsualizar");
        if (!EsRutaSegura(nombre)) throw new InvalidDataException("Entrada bloqueada: la ruta contiene traversal o una ruta absoluta");
        if (tamaño < 0) throw new InvalidDataException("El contenedor no declara un tamaño válido para esta entrada");
        if (tamaño > MaximoEntradaBytes)
            throw new InvalidDataException("La entrada supera el límite de 64 MB para lectura directa");
        if (RatioExcedido(tamaño, comprimido))
            throw new InvalidDataException("Entrada bloqueada por una razón de descompresión mayor que 200:1");
    }

    public static bool RatioExcedido(long tamaño, long comprimido) =>
        tamaño > 1024 * 1024 && comprimido > 0 && tamaño / (double)comprimido > RatioMaximo;

    public static bool EsRutaSegura(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre) || nombre.IndexOf('\0') >= 0) return false;
        string normal = nombre.Replace('\\', '/');
        if (normal.StartsWith('/') || normal.StartsWith("//") || (normal.Length >= 2 && normal[1] == ':')) return false;
        foreach (string segmento in normal.Split('/'))
            if (segmento == "..") return false;
        return true;
    }

    private static byte[] CopiarLimitado(Stream origen, long limite)
    {
        using var memoria = new MemoryStream();
        var buffer = new byte[128 * 1024];
        long total = 0;
        while (true)
        {
            int permitido = (int)Math.Min(buffer.Length, limite + 1 - total);
            if (permitido <= 0) throw new InvalidDataException("La entrada supera el límite real de 64 MB");
            int leido = origen.Read(buffer, 0, permitido);
            if (leido <= 0) break;
            memoria.Write(buffer, 0, leido);
            total += leido;
            if (total > limite) throw new InvalidDataException("La entrada supera el límite real de 64 MB");
        }
        return memoria.ToArray();
    }

    private static string NombreParaFlujo(string ruta)
    {
        string nombre = Path.GetFileName(ruta);
        foreach (string ext in new[] { ".gzip", ".gz", ".bz2", ".xz", ".zst", ".zstd", ".lz4" })
            if (nombre.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return nombre[..^ext.Length];
        return nombre + ".contenido";
    }

    private static long SumarLimitado(long actual, long incremento)
    {
        if (incremento <= 0) return actual;
        return actual > long.MaxValue - incremento ? long.MaxValue : actual + incremento;
    }
}
