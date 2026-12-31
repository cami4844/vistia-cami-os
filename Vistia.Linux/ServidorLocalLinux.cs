using System.Net;
using System.Text;
using Vistia.Core;

namespace Vistia.Linux;

/// <summary>Recursos locales para NativeWebView; solo loopback, sin internet ni archivos remotos.</summary>
internal sealed class ServidorLocalLinux : IDisposable
{
    private readonly string _raiz;
    private readonly HttpListener _http = new();
    private readonly CancellationTokenSource _cancelacion = new();
    private readonly ConversionMedia _media = new();
    private readonly MediaMiniaturas _miniaturas = new();
    private readonly GeneradorEstado _generador;
    private readonly Config _config;
    private readonly object _candado = new();
    private string _archivoActual = "";
    private ModoVista _modoActual = ModoVista.Tarjeta;
    private string _jsonActual = "{}";
    private bool _listo;
    private bool _dentroZip;
    private int _zipIndice;
    private string _zipExt = "";
    private string _zipNombre = "";
    private readonly List<EntradaNav> _atras = new();
    private readonly List<EntradaNav> _adelante = new();
    private bool _historialValido;
    private int _version;

    private sealed record EntradaNav(string Ruta, bool EsZip, int ZipIndice, string ZipExt, string ZipNombre);

    public ServidorLocalLinux(string raizAssets)
    {
        _raiz = Path.GetFullPath(raizAssets);
        _generador = new GeneradorEstado(_media);
        _config = Config.Cargar();
        _jsonActual = "{\"modo\":\"tarjeta\",\"tema\":\"" + _config.TemaEfectivo + "\",\"nombre\":\"Selecciona un archivo con Vistia\",\"cat\":\"archivo\",\"tam\":0}";
        _listo = true;
    }

    public string Origen { get; private set; } = "";
    public string RutaActual => _archivoActual;
    public string Tema => _config.TemaEfectivo;
    public string PreferenciaTema => _config.tema;
    public bool EnZipInterno => _dentroZip;
    public bool PuedeAtras => _atras.Count > 0;
    public bool PuedeAdelante => _adelante.Count > 0;
    public bool PuedeSubir
    {
        get
        {
            string actual = _archivoActual;
            if (string.IsNullOrEmpty(actual)) return false;
            try
            {
                string recorte = actual.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string? padre = Directory.Exists(actual) ? Path.GetDirectoryName(recorte) : Path.GetDirectoryName(actual);
                return !string.IsNullOrEmpty(padre) && Directory.Exists(padre) && !string.Equals(padre, recorte, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
    }
    public bool PuedeVolver => PuedeAtras;
    public string NavJson => ConstruirNavJson();

    public void Iniciar()
    {
        int puerto;
        var sonda = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        sonda.Start();
        puerto = ((IPEndPoint)sonda.LocalEndpoint).Port;
        sonda.Stop();
        Origen = "http://127.0.0.1:" + puerto;
        _http.Prefixes.Add(Origen + "/");
        _http.Start();
        _ = Task.Run(AtenderAsync);
        Registro.Escribir("LINUX servidor local " + Origen);
    }

    public string DocumentoVisor()
    {
        string html = File.ReadAllText(Path.Combine(_raiz, "viewer.html"), Encoding.UTF8);
        string baseYCanal = "<base href=\"" + Origen + "/\">\n" + CanalJavascript + "\n";
        return html.Replace("<head>", "<head>\n" + baseYCanal, StringComparison.OrdinalIgnoreCase);
    }

    private const string CanalJavascript = """
<script>
(function () {
    const oyentes = [];
    window.chrome = window.chrome || {};
    window.chrome.webview = {
        postMessage: dato => { try { invokeCSharpAction(JSON.stringify(dato)); } catch (e) { } },
        addEventListener: (tipo, oyente) => { if (tipo === 'message') oyentes.push(oyente); }
    };
    window.__vistiaRecibir = dato => {
        for (const oyente of oyentes) { try { oyente({ data: dato }); } catch (e) { } }
    };
})();
</script>
""";

    public void EstablecerArchivo(string ruta, bool conservarHistorial = false)
    {
        if (!conservarHistorial)
        {
            _atras.Clear();
            _adelante.Clear();
            _historialValido = false;
            _dentroZip = false;
        }
        var (modo, _) = PreviewRouter.Clasificar(ruta);
        if (modo == ModoVista.ImagenNativa) modo = ModoVista.ImagenWeb;
        if (modo == ModoVista.ImagenWeb && Path.GetExtension(ruta).Equals(".avif", StringComparison.OrdinalIgnoreCase)) modo = ModoVista.ImagenExtendida;
        int version;
        string nav;
        lock (_candado)
        {
            _archivoActual = ruta;
            _modoActual = modo;
            _jsonActual = "{}";
            _listo = false;
            version = ++_version;
            nav = ConstruirNavJson();
        }
        _media.CancelarTodo();
        _miniaturas.Cancelar();
        _ = Task.Run(() =>
        {
            string json;
            try
            {
                json = _generador.Generar(ruta, modo, _config.TemaEfectivo, _config.autogiro, conservarHistorial && _atras.Count > 0);
                json = AgregarArchivoId(json, ruta);
                json = InsertarCampoJson(json, "nav", nav);
            }
            catch (Exception ex)
            {
                json = "{\"modo\":\"tarjeta\",\"tema\":\"" + _config.TemaEfectivo + "\",\"nombre\":" + JsonEncoderEscape.Escape(Path.GetFileName(ruta)) + ",\"error\":" + JsonEncoderEscape.Escape(ex.Message) + "}";
                json = InsertarCampoJson(json, "nav", nav);
            }
            lock (_candado)
            {
                if (version == _version) { _jsonActual = json; _listo = true; _historialValido = true; }
            }
        });
    }

    public string JsonActual { get { lock (_candado) return _jsonActual; } }

    public async Task<string> EsperarJsonAsync()
    {
        for (int intento = 0; intento < 1200; intento++)
        {
            lock (_candado) { if (_listo) return _jsonActual; }
            await Task.Delay(50, _cancelacion.Token);
        }
        throw new TimeoutException("La preparación del archivo tardó demasiado");
    }

    public void ZipInterno(int indice, string ext, string nombre)
    {
        string ruta = _archivoActual;
        if (ruta == "" || !File.Exists(ruta)) return;
        EmpujarActual();
        var (modo, _) = PreviewRouter.Clasificar("a." + ext);
        if (modo == ModoVista.ImagenNativa) modo = ModoVista.ImagenWeb;
        if (modo == ModoVista.Html) modo = ModoVista.Texto;
        if (modo is ModoVista.Zip or ModoVista.Carpeta or ModoVista.Sqlite or ModoVista.ImagenExtendida) modo = ModoVista.Tarjeta;
        string modoJs = modo.ToString().ToLowerInvariant();
        string nav;
        string json;
        lock (_candado)
        {
            _dentroZip = true;
            _zipIndice = indice;
            _zipExt = ext;
            _zipNombre = nombre;
            bool editable = EdicionTexto.EsEditableExtension(ext) && modo is ModoVista.Texto or ModoVista.Markdown or ModoVista.Hoja;
            json = "{\"modo\":\"" + modoJs + "\",\"ext\":" + JsonEncoderEscape.Escape(ext) + ",\"nombre\":" + JsonEncoderEscape.Escape(nombre) +
                ",\"zipi\":" + indice + ",\"zipVolver\":1,\"zipNombre\":" + JsonEncoderEscape.Escape(Path.GetFileName(ruta)) +
                ",\"editable\":" + (editable ? "true" : "false") + ",\"editableDirecto\":false" +
                ",\"tema\":\"" + _config.TemaEfectivo + "\",\"autogiro\":" + (_config.autogiro ? "true" : "false") + "}";
            json = AgregarArchivoId(json, ruta);
            nav = ConstruirNavJson();
            _jsonActual = InsertarCampoJson(json, "nav", nav);
            _listo = true;
            _version++;
            _historialValido = true;
        }
    }

    public void ZipVolver() => Atras();

    public bool CarpetaInterna(string nombre)
    {
        if (!Directory.Exists(_archivoActual) || string.IsNullOrWhiteSpace(nombre)) return false;
        try
        {
            string baseRuta = Path.GetFullPath(_archivoActual);
            string destino = Path.GetFullPath(Path.Combine(baseRuta, nombre));
            string prefijo = baseRuta.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!destino.StartsWith(prefijo, StringComparison.Ordinal) || (!File.Exists(destino) && !Directory.Exists(destino))) return false;
            EmpujarActual();
            EstablecerArchivo(destino, conservarHistorial: true);
            return true;
        }
        catch { return false; }
    }

    public void CarpetaVolver() => Atras();

    // ---------- historial atrás / adelante ----------

    private EntradaNav CapturarActual() => new(_archivoActual, _dentroZip, _zipIndice, _zipExt, _zipNombre);

    private static bool Iguales(EntradaNav a, EntradaNav b) =>
        a.EsZip == b.EsZip && a.ZipIndice == b.ZipIndice &&
        string.Equals(a.Ruta, b.Ruta, StringComparison.OrdinalIgnoreCase);

    private void EmpujarActual()
    {
        if (!_historialValido)
        {
            _atras.Clear();
            _adelante.Clear();
            return;
        }
        var actual = CapturarActual();
        if (_atras.Count == 0 || !Iguales(_atras[^1], actual))
        {
            _atras.Add(actual);
            while (_atras.Count > 100) _atras.RemoveAt(0);
        }
        _adelante.Clear();
    }

    public void Atras()
    {
        if (_atras.Count == 0) return;
        var destino = _atras[^1];
        _atras.RemoveAt(_atras.Count - 1);
        _adelante.Add(CapturarActual());
        Restaurar(destino);
    }

    public void Adelante()
    {
        if (_adelante.Count == 0) return;
        var destino = _adelante[^1];
        _adelante.RemoveAt(_adelante.Count - 1);
        _atras.Add(CapturarActual());
        Restaurar(destino);
    }

    private void Restaurar(EntradaNav e)
    {
        if (e.EsZip)
        {
            lock (_candado)
            {
                _archivoActual = e.Ruta;
                _dentroZip = true;
                _zipIndice = e.ZipIndice;
                _zipExt = e.ZipExt;
                _zipNombre = e.ZipNombre;
                var (modo, _) = PreviewRouter.Clasificar("a." + e.ZipExt);
                if (modo == ModoVista.ImagenNativa) modo = ModoVista.ImagenWeb;
                if (modo == ModoVista.Html) modo = ModoVista.Texto;
                if (modo is ModoVista.Zip or ModoVista.Carpeta or ModoVista.Sqlite or ModoVista.ImagenExtendida) modo = ModoVista.Tarjeta;
                _modoActual = modo;
                bool editable = EdicionTexto.EsEditableExtension(e.ZipExt) && modo is ModoVista.Texto or ModoVista.Markdown or ModoVista.Hoja;
                string json = "{\"modo\":\"" + modo.ToString().ToLowerInvariant() + "\",\"ext\":" + JsonEncoderEscape.Escape(e.ZipExt) +
                    ",\"nombre\":" + JsonEncoderEscape.Escape(e.ZipNombre) + ",\"zipi\":" + e.ZipIndice +
                    ",\"zipVolver\":1,\"zipNombre\":" + JsonEncoderEscape.Escape(Path.GetFileName(e.Ruta)) +
                    ",\"editable\":" + (editable ? "true" : "false") + ",\"editableDirecto\":false" +
                    ",\"tema\":\"" + _config.TemaEfectivo + "\",\"autogiro\":" + (_config.autogiro ? "true" : "false") + "}";
                json = AgregarArchivoId(json, e.Ruta);
                json = InsertarCampoJson(json, "nav", ConstruirNavJson());
                _jsonActual = json;
                _listo = true;
                _version++;
            }
            return;
        }
        _dentroZip = false;
        EstablecerArchivo(e.Ruta, conservarHistorial: true);
    }

    /// <summary>Sube a la carpeta que contiene el archivo o carpeta actual.</summary>
    public void Subir()
    {
        string actual = _archivoActual;
        if (string.IsNullOrEmpty(actual)) return;
        string recorte = actual.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string? padre = Directory.Exists(actual) ? Path.GetDirectoryName(recorte) : Path.GetDirectoryName(actual);
        if (string.IsNullOrEmpty(padre) || string.Equals(padre, recorte, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(padre)) return;
        EmpujarActual();
        _dentroZip = false;
        EstablecerArchivo(padre, conservarHistorial: true);
    }

    /// <summary>Navega a una ruta elegida en las migas de pan.</summary>
    public void NavRuta(string ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta)) return;
        ruta = ruta.Trim();
        if (!File.Exists(ruta) && !Directory.Exists(ruta)) return;
        EmpujarActual();
        _dentroZip = false;
        EstablecerArchivo(ruta, conservarHistorial: true);
    }

    private string ConstruirNavJson()
    {
        string actual = _archivoActual;
        if (string.IsNullOrEmpty(actual)) return "";
        var migas = new List<(string T, string? Ruta)>();
        if (_dentroZip)
        {
            AgregarCarpetas(migas, Path.GetDirectoryName(actual) ?? "");
            migas.Add((Path.GetFileName(actual), actual));
            migas.Add((_zipNombre, null));
        }
        else if (Directory.Exists(actual))
        {
            string recorte = actual.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string? padre = Path.GetDirectoryName(recorte);
            AgregarCarpetas(migas, padre ?? "");
            string nombre = Path.GetFileName(recorte);
            migas.Add((string.IsNullOrEmpty(nombre) ? actual : nombre, null));
        }
        else
        {
            AgregarCarpetas(migas, Path.GetDirectoryName(actual) ?? "");
            migas.Add((Path.GetFileName(actual), null));
        }
        var sb = new StringBuilder();
        sb.Append("{\"puedeAtras\":").Append(_atras.Count > 0 ? "true" : "false")
          .Append(",\"puedeAdelante\":").Append(_adelante.Count > 0 ? "true" : "false")
          .Append(",\"puedeSubir\":").Append(PuedeSubir ? "true" : "false")
          .Append(",\"migas\":[");
        for (int i = 0; i < migas.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append("{\"t\":").Append(JsonEncoderEscape.Escape(migas[i].T));
            if (migas[i].Ruta is { } r && i < migas.Count - 1)
                sb.Append(",\"ruta\":").Append(JsonEncoderEscape.Escape(r));
            sb.Append('}');
        }
        sb.Append("]}");
        return sb.ToString();
    }

    private static void AgregarCarpetas(List<(string T, string? Ruta)> migas, string carpeta)
    {
        if (string.IsNullOrWhiteSpace(carpeta)) return;
        string full;
        try { full = Path.GetFullPath(carpeta); } catch { return; }
        string? raiz = Path.GetPathRoot(full);
        if (string.IsNullOrEmpty(raiz)) return;
        var partes = new List<(string T, string? Ruta)>();
        string etiquetaRaiz = raiz.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (etiquetaRaiz.Length == 0) etiquetaRaiz = raiz;
        partes.Add((etiquetaRaiz, raiz));
        string resto = full.Substring(raiz.Length).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (resto.Length > 0)
        {
            string acum = raiz;
            foreach (var seg in resto.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries))
            {
                acum = Path.Combine(acum, seg);
                partes.Add((seg, acum));
            }
        }
        const int max = 5;
        if (partes.Count > max)
        {
            migas.Add(("…", partes[partes.Count - max].Ruta));
            for (int i = partes.Count - max + 1; i < partes.Count; i++) migas.Add(partes[i]);
        }
        else migas.AddRange(partes);
    }

    private static string InsertarCampoJson(string json, string campo, string valorJson)
    {
        if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(valorJson)) return json;
        int cierre = json.LastIndexOf('}');
        if (cierre < 0) return json;
        string antes = json.Substring(0, cierre);
        bool vacio = antes.TrimEnd().EndsWith("{", StringComparison.Ordinal);
        return antes + (vacio ? "" : ",") + "\"" + campo + "\":" + valorJson + json.Substring(cierre);
    }

    public void AlternarTema()
    {
        _config.AlternarTema();
        RefrescarVistaTema();
    }

    public void EstablecerTema(string tema)
    {
        if (tema is not ("auto" or "claro" or "oscuro")) return;
        _config.tema = tema;
        _config.Guardar();
        RefrescarVistaTema();
    }

    private void RefrescarVistaTema()
    {
        if (_dentroZip) { Restaurar(CapturarActual()); return; }
        if (File.Exists(_archivoActual) || Directory.Exists(_archivoActual)) EstablecerArchivo(_archivoActual, conservarHistorial: true);
    }

    private string AgregarArchivoId(string json, string ruta)
    {
        int cierre = json.LastIndexOf('}');
        if (cierre < 0 || ruta.Length == 0) return json;
        return json.Substring(0, cierre) + ",\"archivoId\":\"" + _media.IdPara(ruta) + "\"" + json.Substring(cierre);
    }

    private async Task AtenderAsync()
    {
        while (!_cancelacion.IsCancellationRequested)
        {
            HttpListenerContext? contexto = null;
            try
            {
                contexto = await _http.GetContextAsync().WaitAsync(_cancelacion.Token);
                await ProcesarAsync(contexto);
            }
            catch (OperationCanceledException) { break; }
            catch (HttpListenerException) when (_cancelacion.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                Registro.Escribir("LINUX HTTP " + ex.Message);
                if (contexto != null) await ResponderBytes(contexto, Encoding.UTF8.GetBytes("Error local"), "text/plain", 500);
            }
        }
    }

    private async Task ProcesarAsync(HttpListenerContext contexto)
    {
        var solicitud = contexto.Request;
        string ruta = solicitud.Url?.AbsolutePath ?? "/";
        if (!IPAddress.IsLoopback(solicitud.RemoteEndPoint.Address)) { await ResponderBytes(contexto, [], "text/plain", 403); return; }

        if (ruta == "/viewer.html")
        {
            await ResponderBytes(contexto, Encoding.UTF8.GetBytes(DocumentoVisor()), "text/html; charset=utf-8"); return;
        }
        if (ruta == "/guardar-texto")
        {
            await AtenderGuardarTextoAsync(contexto); return;
        }
        if (ruta == "/zip-extraer")
        {
            await AtenderExtraerZipAsync(contexto); return;
        }
        if (ruta == "/zip-carpeta")
        {
            await AtenderCarpetaZip(contexto); return;
        }
        if (ruta == "/carpeta-archivo")
        {
            await AtenderArchivoCarpeta(contexto); return;
        }
        if (ruta.StartsWith("/raw/"))
        {
            string actualRaw = _archivoActual;
            string idRaw = ValorConsulta(solicitud, "id");
            if (actualRaw == "" || !File.Exists(actualRaw) || (idRaw.Length > 0 && idRaw != _media.IdPara(actualRaw)))
            { await ResponderBytes(contexto, [], "text/plain", 409); return; }
            await ResponderArchivo(contexto, actualRaw, TipoArchivo(actualRaw)); return;
        }
        if (ruta.StartsWith("/css/") || ruta.StartsWith("/app/") || ruta.StartsWith("/js/") || ruta.StartsWith("/iconos/"))
        {
            string fisico = RutaSegura(ruta.TrimStart('/'));
            bool cacheLib = ruta.StartsWith("/js/");
            if (fisico != "" && File.Exists(fisico)) await ResponderArchivo(contexto, fisico, TipoArchivo(fisico), cache: cacheLib);
            else await ResponderBytes(contexto, [], "text/plain", 404);
            return;
        }
        if (ruta == "/estado.json" || ruta == "/folder.json")
        {
            string json; bool listo;
            lock (_candado) { json = _jsonActual; listo = _listo; }
            await ResponderBytes(contexto, Encoding.UTF8.GetBytes(listo ? json : "{\"estado\":\"preparando\"}"), "application/json", listo ? 200 : 202);
            return;
        }
        if (ruta.StartsWith("/file/"))
        {
            string actual = _archivoActual;
            string id = ValorConsulta(solicitud, "id");
            if (actual == "" || !File.Exists(actual) || (id.Length > 0 && id != _media.IdPara(actual)))
            { await ResponderBytes(contexto, [], "text/plain", 409); return; }
            string ext3d = Path.GetExtension(actual).TrimStart('.').ToLowerInvariant();
            if (ext3d is "stl" or "obj" or "ply")
            {
                var glb = Convertidor3d.Convertir(actual, ext3d);
                if (glb is { Length: > 0 }) { await ResponderBytes(contexto, glb, "model/gltf-binary"); return; }
            }
            await ResponderArchivo(contexto, actual, TipoArchivo(actual)); return;
        }
        if (ruta.StartsWith("/image-cache/"))
        {
            string nombre = Path.GetFileName(Uri.UnescapeDataString(ruta["/image-cache/".Length..]));
            string fisico = Path.Combine(Registro.CarpetaDatos, "cache", "imagenes", nombre);
            if (File.Exists(fisico)) await ResponderArchivo(contexto, fisico, "image/png");
            else await ResponderBytes(contexto, [], "image/png", 404);
            return;
        }
        if (ruta.StartsWith("/zipfile/")) { await ServirZipInterno(contexto, ruta); return; }
        if (ruta.StartsWith("/html/")) { await ServirHtml(contexto, ruta); return; }
        if (ruta == "/sqlite-tabla")
        {
            string actual = _archivoActual;
            string id = ValorConsulta(solicitud, "id");
            if (_modoActual != ModoVista.Sqlite || id != _media.IdPara(actual))
            { await ResponderBytes(contexto, [], "text/plain", 409); return; }
            int.TryParse(ValorConsulta(solicitud, "i"), out int indice);
            int.TryParse(ValorConsulta(solicitud, "offset"), out int offset);
            await ResponderBytes(contexto, Encoding.UTF8.GetBytes(SqliteReader.LeerTabla(actual, indice, Math.Max(0, offset))), "application/json");
            return;
        }
        if (ruta == "/media-preparar" || ruta == "/media-forzar")
        {
            string actual = _archivoActual;
            string id = ValorConsulta(solicitud, "id");
            if (actual == "" || id != _media.IdPara(actual)) { await ResponderBytes(contexto, [], "application/json", 409); return; }
            var trabajo = ruta == "/media-forzar" ? _media.Forzar(actual) : _media.Solicitar(actual);
            await ResponderBytes(contexto, Encoding.UTF8.GetBytes(JsonMedia(trabajo)), "application/json"); return;
        }
        if (ruta == "/media-estado")
        {
            var trabajo = _media.Obtener(ValorConsulta(solicitud, "id"));
            await ResponderBytes(contexto, Encoding.UTF8.GetBytes(trabajo == null ? "{\"estado\":\"error\",\"mensaje\":\"Preparación no encontrada\"}" : JsonMedia(trabajo)), "application/json", trabajo == null ? 404 : 200);
            return;
        }
        if (ruta.StartsWith("/media-cache/"))
        {
            var trabajo = _media.Obtener(ruta["/media-cache/".Length..]);
            if (trabajo == null || trabajo.Estado != "lista" || !File.Exists(trabajo.Salida)) await ResponderBytes(contexto, [], "text/plain", 404);
            else await ResponderArchivo(contexto, trabajo.Salida, trabajo.Mime);
            return;
        }
        if (ruta == "/miniaturas-estado")
        {
            string actual = _archivoActual;
            string id = ValorConsulta(solicitud, "id");
            if (actual == "" || id != _media.IdPara(actual)) await ResponderBytes(contexto, [], "application/json", 409);
            else await ResponderBytes(contexto, Encoding.UTF8.GetBytes(_miniaturas.Estado(actual, id)), "application/json");
            return;
        }
        if (ruta == "/miniatura")
        {
            string? sprite = _miniaturas.Sprite(ValorConsulta(solicitud, "id"));
            if (sprite == null) await ResponderBytes(contexto, [], "image/jpeg", 404);
            else await ResponderArchivo(contexto, sprite, "image/jpeg");
            return;
        }
        if (ruta == "/ping") { await ResponderBytes(contexto, "ok"u8.ToArray(), "text/plain"); return; }
        await ResponderBytes(contexto, [], "text/plain", 404);
    }

    private static async Task<(string Cuerpo, bool Excedido)> LeerCuerpoAsync(HttpListenerRequest solicitud, int limite)
    {
        using var memoria = new MemoryStream();
        byte[] buffer = new byte[64 * 1024];
        int total = 0;
        while (total <= limite)
        {
            int leido = await solicitud.InputStream.ReadAsync(buffer, 0, Math.Min(buffer.Length, limite + 1 - total));
            if (leido <= 0) break;
            memoria.Write(buffer, 0, leido);
            total += leido;
        }
        if (total > limite) return ("", true);
        return (Encoding.UTF8.GetString(memoria.ToArray()), false);
    }

    private async Task AtenderGuardarTextoAsync(HttpListenerContext contexto)
    {
        if (!string.Equals(contexto.Request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
        { await ResponderBytes(contexto, Encoding.UTF8.GetBytes("{\"ok\":false,\"mensaje\":\"Se requiere POST\"}"), "application/json", 405); return; }
        var (cuerpo, excedido) = await LeerCuerpoAsync(contexto.Request, EdicionTexto.MaximoCuerpoBytes);
        if (excedido)
        { await ResponderBytes(contexto, Encoding.UTF8.GetBytes("{\"ok\":false,\"mensaje\":\"El contenido supera el límite permitido\"}"), "application/json", 413); return; }
        string idInformado = "";
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(cuerpo);
            if (doc.RootElement.TryGetProperty("id", out var id)) idInformado = id.GetString() ?? "";
        }
        catch { }
        string actual; ModoVista modo;
        lock (_candado) { actual = _archivoActual; modo = _modoActual; }
        string esperado = actual == "" ? "" : _media.IdPara(actual);
        var (codigo, json) = EdicionTexto.Guardar(actual, modo, idInformado, esperado, cuerpo);
        await ResponderBytes(contexto, Encoding.UTF8.GetBytes(json), "application/json", codigo);
    }

    private async Task AtenderExtraerZipAsync(HttpListenerContext contexto)
    {
        if (!string.Equals(contexto.Request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
        { await ResponderBytes(contexto, Encoding.UTF8.GetBytes("{\"ok\":false,\"mensaje\":\"Se requiere POST\"}"), "application/json", 405); return; }
        var (cuerpo, _) = await LeerCuerpoAsync(contexto.Request, 64 * 1024);
        string idInformado = "", nombre = "", ext = "";
        int indice = -1;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(cuerpo);
            var raiz = doc.RootElement;
            if (raiz.TryGetProperty("id", out var id)) idInformado = id.GetString() ?? "";
            if (raiz.TryGetProperty("nombre", out var n)) nombre = n.GetString() ?? "";
            if (raiz.TryGetProperty("ext", out var x)) ext = x.GetString() ?? "";
            if (raiz.TryGetProperty("i", out var i) && i.TryGetInt32(out int v)) indice = v;
        }
        catch { }
        string actual;
        lock (_candado) { actual = _archivoActual; }
        string esperado = actual == "" ? "" : _media.IdPara(actual);
        var (codigo, json) = EdicionTexto.ExtraerCopia(actual, idInformado, esperado, indice, nombre, ext);
        await ResponderBytes(contexto, Encoding.UTF8.GetBytes(json), "application/json", codigo);
    }

    private async Task AtenderArchivoCarpeta(HttpListenerContext contexto)
    {
        string actual; ModoVista modo;
        lock (_candado) { actual = _archivoActual; modo = _modoActual; }
        string id = ValorConsulta(contexto.Request, "id");
        if (modo != ModoVista.Carpeta || actual == "" || !Directory.Exists(actual) || id != _media.IdPara(actual))
        { await ResponderBytes(contexto, Encoding.UTF8.GetBytes("La carpeta cambió"), "text/plain", 409); return; }
        string hijo = EdicionTexto.HijoSeguro(actual, ValorConsulta(contexto.Request, "nombre"));
        if (hijo == "")
        { await ResponderBytes(contexto, Encoding.UTF8.GetBytes("Archivo no permitido"), "text/plain", 403); return; }
        string ext = Path.GetExtension(hijo).ToLowerInvariant();
        if (ext is ".html" or ".htm" or ".svg" or ".xhtml")
            contexto.Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
        await ResponderArchivo(contexto, hijo, TipoArchivo(hijo));
    }

    private async Task AtenderCarpetaZip(HttpListenerContext contexto)
    {
        string actual; ModoVista modo;
        lock (_candado) { actual = _archivoActual; modo = _modoActual; }
        string id = ValorConsulta(contexto.Request, "id");
        if (modo != ModoVista.Zip || actual == "" || !File.Exists(actual) || id != _media.IdPara(actual))
        { await ResponderBytes(contexto, Encoding.UTF8.GetBytes("{\"error\":\"El comprimido cambió o no está abierto\"}"), "application/json", 409); return; }
        try
        {
            string json = await Task.Run(() => Contenedores.ListarCarpetaZipJson(actual, ValorConsulta(contexto.Request, "carpeta")));
            await ResponderBytes(contexto, Encoding.UTF8.GetBytes(json), "application/json");
        }
        catch (Exception ex)
        {
            await ResponderBytes(contexto, Encoding.UTF8.GetBytes("{\"error\":" + JsonEncoderEscape.Escape(ex.Message) + "}"), "application/json", 400);
        }
    }

    private async Task ServirZipInterno(HttpListenerContext contexto, string ruta)
    {
        string[] partes = ruta.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string actual = _archivoActual;
        string id = ValorConsulta(contexto.Request, "id");
        if (partes.Length < 2 || !int.TryParse(partes[1], out int indice) || actual == "" || !File.Exists(actual) ||
            (id.Length > 0 && id != _media.IdPara(actual)))
        { await ResponderBytes(contexto, [], "text/plain", 400); return; }
        try
        {
            byte[] datos = await Task.Run(() => Contenedores.LeerEntrada(actual, indice));
            string ext = partes.Length > 2 ? partes[2] : "";
            string tipo = TipoPorExtension("." + ext.TrimStart('.'));
            string rango = contexto.Request.Headers["Range"] ?? "";
            if (rango.Length > 0)
            {
                if (!RangoHttp.Intentar(rango, datos.LongLength, out var parcial))
                {
                    contexto.Response.Headers["Content-Range"] = $"bytes */{datos.LongLength}";
                    await ResponderBytes(contexto, [], tipo, 416);
                    return;
                }
                int largo = (int)(parcial.Hasta - parcial.Desde + 1);
                byte[] trozo = new byte[largo];
                Buffer.BlockCopy(datos, (int)parcial.Desde, trozo, 0, largo);
                contexto.Response.Headers["Content-Range"] = $"bytes {parcial.Desde}-{parcial.Hasta}/{datos.LongLength}";
                await ResponderBytes(contexto, trozo, tipo, 206);
                return;
            }
            await ResponderBytes(contexto, datos, tipo);
        }
        catch (FileNotFoundException) { await ResponderBytes(contexto, [], "text/plain", 404); }
        catch (InvalidDataException ex) { await ResponderBytes(contexto, Encoding.UTF8.GetBytes(ex.Message), "text/plain", 413); }
    }

    private async Task ServirHtml(HttpListenerContext contexto, string ruta)
    {
        string actual = _archivoActual;
        if (_modoActual != ModoVista.Html || actual == "" || !File.Exists(actual)) { await ResponderBytes(contexto, [], "text/plain", 404); return; }
        string baseDir = Path.GetFullPath(Path.GetDirectoryName(actual) ?? "");
        string rel = Uri.UnescapeDataString(ruta["/html/".Length..]).Replace('/', Path.DirectorySeparatorChar);
        string destino = string.IsNullOrEmpty(rel) || rel.Equals(Path.GetFileName(actual), StringComparison.OrdinalIgnoreCase)
            ? actual : Path.GetFullPath(Path.Combine(baseDir, rel));
        string prefijo = baseDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!destino.Equals(actual, StringComparison.OrdinalIgnoreCase) && !destino.StartsWith(prefijo, StringComparison.Ordinal))
        { await ResponderBytes(contexto, [], "text/plain", 403); return; }
        if (!File.Exists(destino)) { await ResponderBytes(contexto, [], "text/plain", 404); return; }
        contexto.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'none'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; media-src 'self' data: blob:; font-src 'self' data:; connect-src 'none'; frame-src 'self'; object-src 'none'; form-action 'none'; base-uri 'self'; frame-ancestors 'none'";
        await ResponderArchivo(contexto, destino, TipoArchivo(destino));
    }

    private string RutaSegura(string relativa)
    {
        if (relativa.Contains("..")) return "";
        string fisico = Path.GetFullPath(Path.Combine(_raiz, relativa.Replace('/', Path.DirectorySeparatorChar)));
        string prefijo = _raiz.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return fisico.StartsWith(prefijo, StringComparison.Ordinal) ? fisico : "";
    }

    private static string ValorConsulta(HttpListenerRequest solicitud, string clave) => solicitud.QueryString[clave] ?? "";

    private static string JsonMedia(ConversionMedia.TrabajoMedia trabajo) =>
        "{\"estado\":\"" + trabajo.Estado + "\",\"mensaje\":" + JsonEncoderEscape.Escape(trabajo.Mensaje) +
        ",\"progreso\":" + trabajo.Progreso.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
        ",\"url\":\"" + (trabajo.Estado == "lista" ? "/media-cache/" + trabajo.Id : "") + "\"}";

    private static async Task ResponderBytes(HttpListenerContext contexto, byte[] datos, string tipo, int codigo = 200, bool cache = false)
    {
        try
        {
            var respuesta = contexto.Response;
            respuesta.StatusCode = codigo;
            respuesta.ContentType = tipo;
            respuesta.ContentLength64 = datos.LongLength;
            respuesta.Headers["Access-Control-Allow-Origin"] = "null";
            respuesta.Headers["X-Content-Type-Options"] = "nosniff";
            respuesta.Headers["Cache-Control"] = cache ? "max-age=31536000" : "no-store";
            await respuesta.OutputStream.WriteAsync(datos);
            respuesta.Close();
        }
        catch { }
    }

    private static async Task ResponderArchivo(HttpListenerContext contexto, string ruta, string tipo, bool cache = false)
    {
        try
        {
            long total = new FileInfo(ruta).Length;
            var respuesta = contexto.Response;
            respuesta.ContentType = tipo;
            respuesta.Headers["Access-Control-Allow-Origin"] = "null";
            respuesta.Headers["X-Content-Type-Options"] = "nosniff";
            respuesta.Headers["Accept-Ranges"] = "bytes";
            respuesta.Headers["Cache-Control"] = cache ? "max-age=31536000" : "no-store";
            string rango = contexto.Request.Headers["Range"] ?? "";
            long desde = 0, longitud = total;
            if (rango.Length > 0)
            {
                if (!RangoHttp.Intentar(rango, total, out var parcial))
                {
                    respuesta.StatusCode = 416;
                    respuesta.Headers["Content-Range"] = "bytes */" + total;
                    respuesta.ContentLength64 = 0;
                    respuesta.Close();
                    return;
                }
                desde = parcial.Desde;
                longitud = parcial.Hasta - parcial.Desde + 1;
                respuesta.StatusCode = 206;
                respuesta.Headers["Content-Range"] = $"bytes {parcial.Desde}-{parcial.Hasta}/{total}";
            }
            respuesta.ContentLength64 = longitud;
            using (var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                fs.Seek(desde, SeekOrigin.Begin);
                await CopiarLimitado(fs, respuesta.OutputStream, longitud);
            }
            respuesta.Close();
        }
        catch { }
    }

    private static async Task CopiarLimitado(Stream origen, Stream destino, long longitud)
    {
        var buffer = new byte[128 * 1024];
        long restante = longitud;
        while (restante > 0)
        {
            int leido = await origen.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, restante)));
            if (leido <= 0) break;
            await destino.WriteAsync(buffer.AsMemory(0, leido));
            restante -= leido;
        }
    }

    private static string TipoArchivo(string ruta) => TipoPorExtension(Path.GetExtension(ruta));

    private static string TipoPorExtension(string ext) => ext.ToLowerInvariant() switch
    {
        ".html" or ".htm" or ".xhtml" => "text/html; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".js" or ".mjs" => "text/javascript; charset=utf-8",
        ".json" or ".webmanifest" => "application/json; charset=utf-8",
        ".xml" => "application/xml; charset=utf-8",
        ".txt" or ".log" or ".md" => "text/plain; charset=utf-8",
        ".png" => "image/png", ".jpg" or ".jpeg" or ".jpe" => "image/jpeg",
        ".gif" => "image/gif", ".webp" => "image/webp", ".svg" or ".svgz" => "image/svg+xml",
        ".bmp" => "image/bmp", ".ico" => "image/x-icon", ".avif" => "image/avif",
        ".jxl" => "image/jxl", ".heic" => "image/heic", ".heif" => "image/heif",
        ".pdf" or ".ai" => "application/pdf", ".wasm" => "application/wasm",
        ".mp4" or ".m4v" or ".mov" => "video/mp4", ".webm" => "video/webm",
        ".mkv" => "video/x-matroska", ".avi" => "video/x-msvideo", ".wmv" => "video/x-ms-wmv",
        ".flv" => "video/x-flv", ".mpg" or ".mpeg" or ".m2v" => "video/mpeg",
        ".ts" or ".m2ts" or ".mts" or ".m2t" => "video/mp2t", ".3gp" => "video/3gpp", ".3g2" => "video/3gpp2",
        ".mp3" => "audio/mpeg", ".wav" => "audio/wav", ".ogg" or ".oga" or ".opus" => "audio/ogg",
        ".flac" => "audio/flac", ".m4a" => "audio/mp4", ".aac" => "audio/aac", ".wma" => "audio/x-ms-wma",
        ".aiff" or ".aif" => "audio/aiff",
        ".woff2" => "font/woff2", ".woff" => "font/woff", ".ttf" or ".ttc" => "font/ttf", ".otf" => "font/otf",
        _ => "application/octet-stream"
    };

    public void Dispose()
    {
        try { _cancelacion.Cancel(); } catch { }
        try { _http.Stop(); _http.Close(); } catch { }
        _media.CancelarTodo();
        _miniaturas.Cancelar();
        _cancelacion.Dispose();
    }
}
