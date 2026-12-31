using System.Globalization;
using System.Text;

namespace Vistia.Core;

/// <summary>Parsers propios STL/OBJ/PLY a GLB en memoria; nunca ejecutan el contenido.</summary>
public static class Convertidor3d
{
    private const long MaximoArchivo = 256L * 1024 * 1024;
    private const int MaximoTriangulos = 1_000_000;
    private const int MaximoVerticesPly = 2_000_000;
    private const int MaximoCarasPly = 2_000_000;

    public static byte[]? Convertir(string ruta, string ext)
    {
        try
        {
            var archivo = new FileInfo(ruta);
            if (!archivo.Exists || archivo.Length == 0 || archivo.Length > MaximoArchivo) return null;
            return ext switch
            {
                "stl" => DeStl(ruta),
                "obj" => DeObj(ruta),
                "ply" => DePly(ruta),
                _ => null
            };
        }
        catch (Exception ex)
        {
            Registro.Escribir("3D conversion " + ext + ": " + ex.Message);
            return null;
        }
    }

    /// <summary>Metadatos originales de un STL sin convertirlo ni cargar todo el binario en memoria.</summary>
    public static string? Metadatos(string ruta, string ext)
    {
        if (!string.Equals(ext, "stl", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            var fi = new FileInfo(ruta);
            if (!fi.Exists || fi.Length == 0) return null;
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            void Punto(float x, float y, float z)
            {
                if (!Finite(x, y, z)) return;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
            }

            using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            byte[] cab = new byte[84];
            int leido = fs.Read(cab, 0, cab.Length);
            int n = leido >= 84 ? BitConverter.ToInt32(cab, 80) : 0;
            bool binario = leido >= 84 && n > 0 && 84 + (long)n * 50 <= fi.Length;
            int triangulos = 0;
            int vertices = 0;

            if (binario)
            {
                triangulos = Math.Min(n, MaximoTriangulos);
                fs.Seek(84, SeekOrigin.Begin);
                byte[] reg = new byte[50];
                for (int i = 0; i < triangulos; i++)
                {
                    if (fs.Read(reg, 0, 50) < 50) { triangulos = i; break; }
                    for (int v = 0; v < 3; v++)
                        Punto(BitConverter.ToSingle(reg, 12 + v * 12),
                              BitConverter.ToSingle(reg, 16 + v * 12),
                              BitConverter.ToSingle(reg, 20 + v * 12));
                }
            }
            else
            {
                fs.Position = 0;
                using var sr = new StreamReader(fs, Encoding.ASCII);
                string? linea;
                while ((linea = sr.ReadLine()) != null)
                {
                    if (linea.StartsWith("facet normal", StringComparison.OrdinalIgnoreCase)) triangulos++;
                    else if (linea.TrimStart().StartsWith("vertex ", StringComparison.OrdinalIgnoreCase))
                    {
                        var p = linea.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (p.Length >= 4 && Flotante(p[1], out float x) && Flotante(p[2], out float y) && Flotante(p[3], out float z))
                        { Punto(x, y, z); vertices++; }
                    }
                    if (triangulos >= MaximoTriangulos) break;
                }
                if (triangulos == 0) triangulos = vertices / 3;
            }

            string hdr = "";
            for (int i = 0; i < Math.Min(80, leido); i++)
            {
                byte b = cab[i];
                if (b == 0) break;
                hdr += b >= 32 && b < 127 ? (char)b : ' ';
            }
            hdr = hdr.Trim();
            string bbox = vertices > 0 || binario
                ? ",\"min\":[" + Numero(minX) + "," + Numero(minY) + "," + Numero(minZ) + "],\"max\":[" +
                  Numero(maxX) + "," + Numero(maxY) + "," + Numero(maxZ) + "]"
                : "";
            return "{\"formato\":\"STL " + (binario ? "binario" : "ASCII") + "\",\"binario\":" +
                (binario ? "true" : "false") + ",\"triangulos\":" + triangulos + ",\"tam\":" + fi.Length +
                ",\"encabezado\":" + JsonEncoderEscape.Escape(hdr) + bbox +
                ",\"unidades\":\"no declaradas en el formato STL\"}";
        }
        catch { return null; }
    }

    /// <summary>Metadatos ligeros de un G-code de impresión 3D, sin ejecutar nada.</summary>
    public static string? MetadatosGcode(string ruta)
    {
        try
        {
            var fi = new FileInfo(ruta);
            if (!fi.Exists || fi.Length == 0) return null;
            float x = 0, y = 0, z = 0, e = 0;
            bool relXYZ = false, relE = false, inches = false;
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            int capas = 0, segmentos = 0, lineas = 0;
            double filamento = 0, segundos = 0, avance = 1800.0;
            float ultimaZ = float.NaN;
            using var sr = new StreamReader(new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8);
            string? linea;
            while ((linea = sr.ReadLine()) != null && lineas < 250_000)
            {
                lineas++;
                int comentario = linea.IndexOf(';');
                if (comentario >= 0) linea = linea.Substring(0, comentario);
                linea = linea.Trim();
                if (linea.Length == 0) continue;
                var p = linea.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                bool movimiento = false;
                float? nx = null, ny = null, nz = null, ne = null, nf = null;
                foreach (string token in p)
                {
                    char letra = char.ToUpperInvariant(token[0]);
                    if (!Flotante(token.Substring(1), out float valor)) continue;
                    if (letra == 'G' && (int)valor == 90) relXYZ = false;
                    else if (letra == 'G' && (int)valor == 91) relXYZ = true;
                    else if (letra == 'M' && (int)valor == 82) relE = false;
                    else if (letra == 'M' && (int)valor == 83) relE = true;
                    else if (letra == 'G' && ((int)valor == 20 || (int)valor == 21)) inches = (int)valor == 20;
                    else if (letra == 'G' && ((int)valor == 0 || (int)valor == 1 || (int)valor == 2 || (int)valor == 3)) movimiento = true;
                    else if (letra == 'X') nx = valor;
                    else if (letra == 'Y') ny = valor;
                    else if (letra == 'Z') nz = valor;
                    else if (letra == 'E') ne = valor;
                    else if (letra == 'F') nf = valor;
                }
                if (inches) { if (nx.HasValue) nx *= 25.4f; if (ny.HasValue) ny *= 25.4f; if (nz.HasValue) nz *= 25.4f; if (ne.HasValue) ne *= 25.4f; if (nf.HasValue) nf *= 25.4f; }
                if (nf.HasValue && nf.Value > 0) avance = nf.Value;
                float x2 = nx.HasValue ? (relXYZ ? x + nx.Value : nx.Value) : x;
                float y2 = ny.HasValue ? (relXYZ ? y + ny.Value : ny.Value) : y;
                float z2 = nz.HasValue ? (relXYZ ? z + nz.Value : nz.Value) : z;
                float e2 = ne.HasValue ? (relE ? e + ne.Value : ne.Value) : e;
                if (movimiento)
                {
                    double distancia = Math.Sqrt(Math.Pow(x2 - x, 2) + Math.Pow(y2 - y, 2) + Math.Pow(z2 - z, 2));
                    segundos += distancia / Math.Max(1.0, avance) * 60.0;
                }
                if (movimiento && e2 > e + 0.0001f)
                {
                    filamento += e2 - e;
                    if (segmentos < MaximoTriangulos * 4) segmentos++;
                    Punto(ref minX, ref maxX, x2); Punto(ref minY, ref maxY, y2); Punto(ref minZ, ref maxZ, z2);
                    if (float.IsNaN(ultimaZ) || MathF.Abs(z2 - ultimaZ) > 0.01f) { capas++; ultimaZ = z2; }
                }
                x = x2; y = y2; z = z2; e = e2;
            }
            string bbox = segmentos > 0
                ? ",\"min\":[" + Numero(minX) + "," + Numero(minY) + "," + Numero(minZ) + "],\"max\":[" +
                  Numero(maxX) + "," + Numero(maxY) + "," + Numero(maxZ) + "]"
                : "";
            return "{\"formato\":\"G-code de impresión 3D\",\"capas\":" + capas + ",\"segmentos\":" + segmentos +
                ",\"filamentoMm\":" + Math.Round(filamento, 1).ToString("0.0", CultureInfo.InvariantCulture) +
                ",\"tiempoSeg\":" + (int)Math.Round(segundos) +
                ",\"tam\":" + fi.Length + bbox + ",\"unidades\":\"milímetros (G21) o pulgadas (G20) según el archivo\"}";
        }
        catch { return null; }
    }

    private static void Punto(ref float minimo, ref float maximo, float valor)
    {
        minimo = Math.Min(minimo, valor);
        maximo = Math.Max(maximo, valor);
    }

    private static byte[]? DeStl(string ruta)
    {
        var datos = File.ReadAllBytes(ruta);
        if (datos.Length < 84) return null;
        int n = BitConverter.ToInt32(datos, 80);
        var pos = new List<float>();
        var nor = new List<float>();

        if (n > 0 && 84 + (long)n * 50 <= datos.Length)
        {
            for (int i = 0; i < n && pos.Count < MaximoTriangulos * 9; i++)
            {
                int o = 84 + i * 50;
                AgregarTriangulo(pos, nor,
                    BitConverter.ToSingle(datos, o + 12), BitConverter.ToSingle(datos, o + 16), BitConverter.ToSingle(datos, o + 20),
                    BitConverter.ToSingle(datos, o + 24), BitConverter.ToSingle(datos, o + 28), BitConverter.ToSingle(datos, o + 32),
                    BitConverter.ToSingle(datos, o + 36), BitConverter.ToSingle(datos, o + 40), BitConverter.ToSingle(datos, o + 44),
                    BitConverter.ToSingle(datos, o), BitConverter.ToSingle(datos, o + 4), BitConverter.ToSingle(datos, o + 8));
            }
        }
        else
        {
            string texto = Encoding.ASCII.GetString(datos);
            var vertices = new List<float>();
            int desde = 0;
            while (vertices.Count < MaximoTriangulos * 9)
            {
                int p = texto.IndexOf("vertex", desde, StringComparison.Ordinal);
                if (p < 0) break;
                string trozo = texto.Substring(p, Math.Min(200, texto.Length - p));
                var partes = trozo.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (partes.Length >= 4 && Flotante(partes[1], out float x) && Flotante(partes[2], out float y) && Flotante(partes[3], out float z))
                {
                    vertices.Add(x); vertices.Add(y); vertices.Add(z);
                }
                desde = p + 6;
            }
            for (int i = 0; i + 8 < vertices.Count; i += 9)
                AgregarTriangulo(pos, nor, vertices[i], vertices[i + 1], vertices[i + 2], vertices[i + 3], vertices[i + 4],
                    vertices[i + 5], vertices[i + 6], vertices[i + 7], vertices[i + 8], 0, 0, 0);
        }
        return pos.Count == 0 ? null : Glb(pos, nor);
    }

    private static byte[]? DeObj(string ruta)
    {
        var vertices = new List<float>();
        var caras = new List<int>();
        foreach (string linea in File.ReadLines(ruta))
        {
            if (linea.StartsWith("v ", StringComparison.Ordinal))
            {
                var p = linea.Substring(2).Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 3 && Flotante(p[0], out float x) && Flotante(p[1], out float y) && Flotante(p[2], out float z))
                {
                    vertices.Add(x); vertices.Add(y); vertices.Add(z);
                }
            }
            else if (linea.StartsWith("f ", StringComparison.Ordinal) && caras.Count < MaximoTriangulos * 3)
            {
                var p = linea.Substring(2).Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                var indices = new List<int>();
                foreach (string grupo in p)
                {
                    int barra = grupo.IndexOf('/');
                    if (int.TryParse(barra >= 0 ? grupo.Substring(0, barra) : grupo, out int valor) && valor != 0) indices.Add(valor);
                }
                for (int k = 2; k < indices.Count && caras.Count < MaximoTriangulos * 3; k++)
                {
                    caras.Add(indices[0]); caras.Add(indices[k - 1]); caras.Add(indices[k]);
                }
            }
        }
        if (vertices.Count < 3 || caras.Count == 0) return null;

        var pos = new List<float>();
        var nor = new List<float>();
        int totalVertices = vertices.Count / 3;
        for (int k = 0; k + 2 < caras.Count; k += 3)
        {
            int a = IndiceObj(caras[k], totalVertices) * 3;
            int b = IndiceObj(caras[k + 1], totalVertices) * 3;
            int c = IndiceObj(caras[k + 2], totalVertices) * 3;
            if (!IndiceValido(a, vertices.Count) || !IndiceValido(b, vertices.Count) || !IndiceValido(c, vertices.Count)) continue;
            AgregarTriangulo(pos, nor, vertices[a], vertices[a + 1], vertices[a + 2], vertices[b], vertices[b + 1],
                vertices[b + 2], vertices[c], vertices[c + 1], vertices[c + 2], 0, 0, 0);
        }
        return pos.Count == 0 ? null : Glb(pos, nor);
    }

    private static int IndiceObj(int valor, int total) => valor > 0 ? valor - 1 : total + valor;
    private static bool IndiceValido(int indice, int totalFloats) => indice >= 0 && indice + 2 < totalFloats;

    private static byte[]? DePly(string ruta)
    {
        var datos = File.ReadAllBytes(ruta);
        int cabezaLarga = Math.Min(datos.Length, 65_536);
        string cabeza = Encoding.ASCII.GetString(datos, 0, cabezaLarga);
        if (!cabeza.StartsWith("ply", StringComparison.Ordinal)) return null;
        int fin = cabeza.IndexOf("end_header", StringComparison.Ordinal);
        if (fin < 0) return null;
        int inicioDatos = fin + "end_header".Length;
        while (inicioDatos < datos.Length && (datos[inicioDatos] == (byte)'\n' || datos[inicioDatos] == (byte)'\r')) inicioDatos++;

        int formato = -1, nVertices = 0, nCaras = 0;
        string seccion = "";
        var propiedades = new List<(string Nombre, string Tipo, int Tamaño)>();
        string tipoConteo = "", tipoIndice = "";
        foreach (string cruda in cabeza.Substring(0, fin).Split('\n'))
        {
            var p = cruda.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0) continue;
            if (p[0] == "format" && p.Length >= 2)
                formato = p[1] switch { "ascii" => 0, "binary_little_endian" => 1, "binary_big_endian" => 2, _ => -1 };
            else if (p[0] == "element" && p.Length >= 3)
            {
                seccion = p[1];
                if (seccion == "vertex") nVertices = Entero(p[2]);
                else if (seccion == "face") nCaras = Entero(p[2]);
            }
            else if (p[0] == "property" && seccion == "vertex" && p.Length >= 3 && p[1] != "list")
                propiedades.Add((p[2], p[1], TamañoTipo(p[1])));
            else if (p[0] == "property" && seccion == "face" && p.Length >= 5 && p[1] == "list")
            {
                tipoConteo = p[2]; tipoIndice = p[3];
            }
        }
        if (formato is < 0 or > 1 || nVertices <= 0 || nCaras <= 0 || nVertices > MaximoVerticesPly || nCaras > MaximoCarasPly) return null;
        if (propiedades.Count == 0 || propiedades.Any(p => p.Tamaño == 0) || TamañoTipo(tipoConteo) == 0 || TamañoTipo(tipoIndice) == 0) return null;

        int stride = propiedades.Sum(p => p.Tamaño);
        int ix = propiedades.FindIndex(p => p.Nombre == "x");
        int iy = propiedades.FindIndex(p => p.Nombre == "y");
        int iz = propiedades.FindIndex(p => p.Nombre == "z");
        if (ix < 0 || iy < 0 || iz < 0) return null;

        var vertices = new List<float>(nVertices * 3);
        var pos = new List<float>();
        var nor = new List<float>();
        if (formato == 1)
        {
            int cursor = inicioDatos;
            for (int i = 0; i < nVertices; i++)
            {
                if (cursor + stride > datos.Length) return null;
                var xyz = new float[3];
                foreach (int buscado in new[] { ix, iy, iz })
                {
                    int offset = cursor + propiedades.Take(buscado).Sum(p => p.Tamaño);
                    xyz[buscado == ix ? 0 : buscado == iy ? 1 : 2] = (float)LeerNumero(datos, offset, propiedades[buscado].Tipo, true);
                }
                vertices.Add(xyz[0]); vertices.Add(xyz[1]); vertices.Add(xyz[2]);
                cursor += stride;
            }
            for (int i = 0; i < nCaras && pos.Count < MaximoTriangulos * 9; i++)
            {
                if (!LeerEntero(datos, ref cursor, tipoConteo, true, out long cantidad) || cantidad < 3 || cantidad > 4096) return null;
                var indices = new int[(int)cantidad];
                for (int k = 0; k < indices.Length; k++)
                {
                    if (!LeerEntero(datos, ref cursor, tipoIndice, true, out long indice) || indice < 0 || indice >= nVertices) return null;
                    indices[k] = (int)indice;
                }
                AgregarCarasPly(indices, vertices, pos, nor);
            }
        }
        else
        {
            using var ms = new MemoryStream(datos, inicioDatos, datos.Length - inicioDatos, writable: false);
            using var sr = new StreamReader(ms, Encoding.ASCII);
            for (int i = 0; i < nVertices; i++)
            {
                string? linea = sr.ReadLine();
                if (linea == null) return null;
                var p = linea.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < propiedades.Count || !Flotante(p[ix], out float x) || !Flotante(p[iy], out float y) || !Flotante(p[iz], out float z)) return null;
                vertices.Add(x); vertices.Add(y); vertices.Add(z);
            }
            for (int i = 0; i < nCaras && pos.Count < MaximoTriangulos * 9; i++)
            {
                string? linea = sr.ReadLine();
                if (linea == null) return null;
                var p = linea.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0 || !int.TryParse(p[0], out int cantidad) || cantidad < 3 || cantidad > 4096 || p.Length < cantidad + 1) return null;
                var indices = new int[cantidad];
                for (int k = 0; k < cantidad; k++)
                    if (!int.TryParse(p[k + 1], out indices[k]) || indices[k] < 0 || indices[k] >= nVertices) return null;
                AgregarCarasPly(indices, vertices, pos, nor);
            }
        }
        return pos.Count == 0 ? null : Glb(pos, nor);
    }

    private static void AgregarCarasPly(IReadOnlyList<int> indices, List<float> vertices, List<float> pos, List<float> nor)
    {
        for (int k = 2; k < indices.Count && pos.Count < MaximoTriangulos * 9; k++)
        {
            int a = indices[0] * 3, b = indices[k - 1] * 3, c = indices[k] * 3; // PLY ya es base cero.
            AgregarTriangulo(pos, nor, vertices[a], vertices[a + 1], vertices[a + 2], vertices[b], vertices[b + 1],
                vertices[b + 2], vertices[c], vertices[c + 1], vertices[c + 2], 0, 0, 0);
        }
    }

    private static int TamañoTipo(string tipo) => tipo switch
    {
        "char" or "int8" or "uchar" or "uint8" => 1,
        "short" or "int16" or "ushort" or "uint16" => 2,
        "int" or "int32" or "uint" or "uint32" or "float" or "float32" => 4,
        "double" or "float64" or "int64" or "uint64" => 8,
        _ => 0
    };

    private static double LeerNumero(byte[] b, int o, string tipo, bool little)
    {
        bool invertir = little != BitConverter.IsLittleEndian;
        byte[] Copia(int n) { var r = new byte[n]; Buffer.BlockCopy(b, o, r, 0, n); if (invertir) Array.Reverse(r); return r; }
        return tipo switch
        {
            "char" or "int8" => (sbyte)b[o],
            "uchar" or "uint8" => b[o],
            "short" or "int16" => BitConverter.ToInt16(Copia(2)),
            "ushort" or "uint16" => BitConverter.ToUInt16(Copia(2)),
            "int" or "int32" => BitConverter.ToInt32(Copia(4)),
            "uint" or "uint32" => BitConverter.ToUInt32(Copia(4)),
            "float" or "float32" => BitConverter.ToSingle(Copia(4)),
            "double" or "float64" => BitConverter.ToDouble(Copia(8)),
            "int64" => BitConverter.ToInt64(Copia(8)),
            "uint64" => BitConverter.ToUInt64(Copia(8)),
            _ => 0
        };
    }

    private static bool LeerEntero(byte[] b, ref int cursor, string tipo, bool little, out long valor)
    {
        int tamaño = TamañoTipo(tipo);
        valor = 0;
        if (tamaño == 0 || cursor < 0 || cursor + tamaño > b.Length) return false;
        double numero = LeerNumero(b, cursor, tipo, little);
        cursor += tamaño;
        if (!double.IsFinite(numero) || numero < long.MinValue || numero > long.MaxValue) return false;
        valor = (long)numero;
        return true;
    }

    private static void AgregarTriangulo(List<float> pos, List<float> nor,
        float ax, float ay, float az, float bx, float by, float bz, float cx, float cy, float cz,
        float nx, float ny, float nz)
    {
        if (pos.Count >= MaximoTriangulos * 9 || !Finite(ax, ay, az, bx, by, bz, cx, cy, cz)) return;
        if (nx == 0 && ny == 0 && nz == 0)
        {
            float ux = bx - ax, uy = by - ay, uz = bz - az;
            float vx = cx - ax, vy = cy - ay, vz = cz - az;
            nx = uy * vz - uz * vy; ny = uz * vx - ux * vz; nz = ux * vy - uy * vx;
        }
        float largo = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
        if (largo > 0 && float.IsFinite(largo)) { nx /= largo; ny /= largo; nz /= largo; }
        pos.AddRange(new[] { ax, ay, az, bx, by, bz, cx, cy, cz });
        nor.AddRange(new[] { nx, ny, nz, nx, ny, nz, nx, ny, nz });
    }

    private static bool Finite(params float[] valores) => valores.All(float.IsFinite);
    private static bool Flotante(string texto, out float valor) => float.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out valor) && float.IsFinite(valor);
    private static int Entero(string texto) => int.TryParse(texto, out int valor) ? valor : 0;

    private static byte[] Glb(List<float> pos, List<float> nor)
    {
        float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
        for (int i = 0; i + 2 < pos.Count; i += 3)
        {
            minX = Math.Min(minX, pos[i]); maxX = Math.Max(maxX, pos[i]);
            minY = Math.Min(minY, pos[i + 1]); maxY = Math.Max(maxY, pos[i + 1]);
            minZ = Math.Min(minZ, pos[i + 2]); maxZ = Math.Max(maxZ, pos[i + 2]);
        }

        var norBytes = new byte[nor.Count * 4];
        Buffer.BlockCopy(nor.ToArray(), 0, norBytes, 0, norBytes.Length);
        int offPos = (norBytes.Length + 3) / 4 * 4;
        var posBytes = new byte[pos.Count * 4];
        Buffer.BlockCopy(pos.ToArray(), 0, posBytes, 0, posBytes.Length);
        int largoBin = offPos + posBytes.Length;
        string json = "{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{\"nodes\":[0]}]," +
            "\"nodes\":[{\"mesh\":0}],\"meshes\":[{\"primitives\":[{\"attributes\":{\"NORMAL\":0,\"POSITION\":1},\"material\":0,\"mode\":4}]}]," +
            "\"materials\":[{\"pbrMetallicRoughness\":{\"baseColorFactor\":[0.79,0.72,0.64,1],\"metallicFactor\":0.05,\"roughnessFactor\":0.55}}]," +
            "\"buffers\":[{\"byteLength\":" + largoBin + "}],\"bufferViews\":[" +
            "{\"buffer\":0,\"byteOffset\":0,\"byteLength\":" + norBytes.Length + "}," +
            "{\"buffer\":0,\"byteOffset\":" + offPos + ",\"byteLength\":" + posBytes.Length + "}],\"accessors\":[" +
            "{\"bufferView\":0,\"componentType\":5126,\"count\":" + nor.Count / 3 + ",\"type\":\"VEC3\"}," +
            "{\"bufferView\":1,\"componentType\":5126,\"count\":" + pos.Count / 3 + ",\"type\":\"VEC3\",\"min\":[" +
            Numero(minX) + "," + Numero(minY) + "," + Numero(minZ) + "],\"max\":[" + Numero(maxX) + "," + Numero(maxY) + "," + Numero(maxZ) + "]}]}";

        byte[] jsonBytes = Encoding.UTF8.GetBytes(json);
        int padJson = (4 - jsonBytes.Length % 4) % 4;
        int padBin = (4 - largoBin % 4) % 4;
        using var salida = new MemoryStream();
        int total = 12 + 8 + jsonBytes.Length + padJson + 8 + largoBin + padBin;
        salida.Write(BitConverter.GetBytes(0x46546C67));
        salida.Write(BitConverter.GetBytes(2));
        salida.Write(BitConverter.GetBytes(total));
        salida.Write(BitConverter.GetBytes(jsonBytes.Length + padJson));
        salida.Write(BitConverter.GetBytes(0x4E4F534A));
        salida.Write(jsonBytes);
        salida.Write(Enumerable.Repeat((byte)0x20, padJson).ToArray());
        salida.Write(BitConverter.GetBytes(largoBin + padBin));
        salida.Write(BitConverter.GetBytes(0x004E4942));
        salida.Write(norBytes);
        salida.Write(new byte[offPos - norBytes.Length]);
        salida.Write(posBytes);
        salida.Write(new byte[padBin]);
        return salida.ToArray();
    }

    private static string Numero(float valor) => valor.ToString("0.000000", CultureInfo.InvariantCulture);
}
