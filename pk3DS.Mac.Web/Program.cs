using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using pk3DS.Mac.Web;

var address = GetLocalAddress();
var app = WebAppHost.Build(args, address);

app.Lifetime.ApplicationStarted.Register(() =>
{
    if (Environment.GetEnvironmentVariable("PK3DS_NO_BROWSER") == "1")
        return;
    try
    {
        var startInfo = OperatingSystem.IsMacOS()
            ? new ProcessStartInfo
            {
                FileName = "open",
                UseShellExecute = false,
            }
            : new ProcessStartInfo(address) { UseShellExecute = true };
        if (OperatingSystem.IsMacOS())
            startInfo.ArgumentList.Add(address);
        Process.Start(startInfo);
    }
    catch
    {
        // The address is logged below if macOS does not have a default browser.
    }
});

app.Logger.LogInformation("pk3DS Mac Web listo en {Address}", address);
app.Run(address);

static string GetLocalAddress()
{
    const int defaultPort = 38473;
    var configured = Environment.GetEnvironmentVariable("PK3DS_PORT");
    if (int.TryParse(configured, out var configuredPort) && configuredPort is >= 1024 and <= 65535)
        return $"http://127.0.0.1:{configuredPort}";

    var port = Enumerable.Range(defaultPort, 20).FirstOrDefault(IsPortAvailable);
    if (port == 0)
        throw new InvalidOperationException($"No hay un puerto local libre entre {defaultPort} y {defaultPort + 19}. Definí PK3DS_PORT para elegir otro.");
    return $"http://127.0.0.1:{port}";
}

static bool IsPortAvailable(int port)
{
    try
    {
        using var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        listener.Stop();
        return true;
    }
    catch (SocketException)
    {
        return false;
    }
}
