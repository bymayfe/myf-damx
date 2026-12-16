using System;
using System.IO;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace DivAcerManagerMax;

/// <summary>Lets a second start of the app open the window of the one that is already running</summary>
public static class SingleInstance
{
    private static readonly string SocketPath = Path.Combine(
        Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } folder ? folder : Path.GetTempPath(),
        $"damx-{Environment.UserName}.sock");

    private static Socket? _listener;

    /// <returns>True if another instance is running; it was asked to show its window if wanted</returns>
    public static bool SignalRunning(bool showWindow)
    {
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Connect(new UnixDomainSocketEndPoint(SocketPath));
            socket.Send([showWindow ? (byte)1 : (byte)0]);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    public static void Listen(Action showWindow)
    {
        try
        {
            File.Delete(SocketPath); // left over from a crash
            _listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            _listener.Bind(new UnixDomainSocketEndPoint(SocketPath));
            _listener.Listen(4);
            _ = AcceptAsync(_listener, showWindow);
        }
        catch (Exception ex) when (ex is SocketException or IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Other instances cannot reach this one: {ex.Message}");
        }
    }

    public static void Stop()
    {
        _listener?.Dispose();
        File.Delete(SocketPath);
    }

    private static async Task AcceptAsync(Socket listener, Action showWindow)
    {
        while (true)
            try
            {
                using var client = await listener.AcceptAsync();
                var buffer = new byte[1];
                if (await client.ReceiveAsync(buffer) == 1 && buffer[0] == 1) showWindow();
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException ex)
            {
                if (ex.SocketErrorCode == SocketError.OperationAborted) return;
                Console.WriteLine($"Lost a message from another instance: {ex.Message}");
            }
    }
}
