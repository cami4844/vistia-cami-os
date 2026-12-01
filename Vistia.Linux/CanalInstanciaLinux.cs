using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Threading;

namespace Vistia.Linux;

/// <summary>Instancia única y entrega de rutas por socket Unix local.</summary>
internal static class CanalInstanciaLinux
{
    private static readonly string RutaSocket = Path.Combine(Path.GetTempPath(),
        "vistia-" + Environment.UserName + ".sock");
    private static Socket? _servidor;
    private static CancellationTokenSource _cancelacion = new();

    public static bool IntentarEntregar(string[] rutas)
    {
        if (!File.Exists(RutaSocket)) return false;
        try
        {
            using var cliente = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            cliente.ReceiveTimeout = 1200;
            cliente.SendTimeout = 1200;
            cliente.Connect(new UnixDomainSocketEndPoint(RutaSocket));
            string json = JsonSerializer.Serialize(new { rutas }) + "\n";
            cliente.Send(Encoding.UTF8.GetBytes(json));
            return true;
        }
        catch
        {
            try { File.Delete(RutaSocket); } catch { }
            return false;
        }
    }

    public static void Iniciar()
    {
        try
        {
            _servidor = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            _servidor.Bind(new UnixDomainSocketEndPoint(RutaSocket));
            _servidor.Listen(4);
            if (!OperatingSystem.IsWindows())
            {
                try { File.SetUnixFileMode(RutaSocket, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { }
            }
            _ = Task.Run(AceptarAsync);
        }
        catch (Exception ex) { Core.Registro.Escribir("LINUX IPC " + ex.Message); }
    }

    private static async Task AceptarAsync()
    {
        while (!_cancelacion.IsCancellationRequested && _servidor != null)
        {
            try
            {
                using var cliente = await _servidor.AcceptAsync(_cancelacion.Token);
                using var flujo = new NetworkStream(cliente, ownsSocket: false);
                var buffer = new byte[65537];
                int leido = await flujo.ReadAsync(buffer, _cancelacion.Token);
                if (leido <= 0 || leido > 65536) continue;
                using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(buffer, 0, leido).Trim());
                var rutas = doc.RootElement.TryGetProperty("rutas", out var items)
                    ? items.EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)).Cast<string>().ToArray()
                    : [];
                await Dispatcher.UIThread.InvokeAsync(() =>
                    (Application.Current as App)?.AbrirRutas(rutas));
                await flujo.WriteAsync("ok"u8.ToArray(), _cancelacion.Token);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { Core.Registro.Escribir("LINUX IPC recepción " + ex.Message); }
        }
    }

    public static void Detener()
    {
        try { _cancelacion.Cancel(); } catch { }
        try { _servidor?.Close(); } catch { }
        _servidor = null;
        try { if (File.Exists(RutaSocket)) File.Delete(RutaSocket); } catch { }
    }
}
