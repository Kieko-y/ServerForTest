using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ServerForTest
{
    internal class Program
    {
        // ==== настройки ====
        static IPAddress listenIp = IPAddress.Any; // на каком адресе слушать
        static int listenPort = 67;                // порт, куда будет подключаться клиент

        static TcpListener? listener;
        static TcpClient? connectedClient;
        static NetworkStream? connectedStream;

        static async Task Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("╔══════════════════════════════════════╗");
            Console.WriteLine("║   Тестер клиента Student (TCP)       ║");
            Console.WriteLine("╚══════════════════════════════════════╝");
            Console.WriteLine($"Слушаю: {listenIp}:{listenPort}\n");
            Console.WriteLine("Команды:");
            Console.WriteLine("  v  — валидный JSON (с Module)");
            Console.WriteLine("  i  — невалидный JSON (текст)");
            Console.WriteLine("  e  — пустой JSON {}");
            Console.WriteLine("  n  — JSON без Module");
            Console.WriteLine("  r  — свой JSON");
            Console.WriteLine("  c  — цикл (5 валидных подряд)");
            Console.WriteLine("  t  — сменить адрес/порт прослушивания");
            Console.WriteLine("  q  — выход\n");

            StartListener();

            while (true)
            {
                Console.Write("> ");
                var cmd = Console.ReadLine()?.Trim().ToLower();
                if (cmd is null or "q") break;

                switch (cmd)
                {
                    case "v": await SendJson(ValidJson()); break;
                    case "i": await SendJson("not a json at all"); break;
                    case "e": await SendJson("{}"); break;
                    case "n": await SendJson("{\"Command\":\"ping\"}"); break;
                    case "r":
                        Console.Write("JSON: ");
                        var raw = Console.ReadLine();
                        if (!string.IsNullOrWhiteSpace(raw)) await SendJson(raw);
                        break;
                    case "c":
                        for (int k = 0; k < 5; k++)
                        {
                            await SendJson(ValidJson(k));
                            await Task.Delay(200);
                        }
                        break;
                    case "t": await ChangeTarget(); break;
                    default: Console.WriteLine("Неизвестная команда"); break;
                }
            }

            listener?.Stop();
        }

        static void StartListener()
        {
            listener = new TcpListener(listenIp, listenPort);
            listener.Start();
            _ = AcceptLoop(listener);
        }

        static async Task AcceptLoop(TcpListener currentListener)
        {
            while (true)
            {
                try
                {
                    var client = await currentListener.AcceptTcpClientAsync();

                    if (connectedClient != null)
                    {
                        Console.WriteLine("Новый клиент подключился, старый отключается");
                        try { connectedClient.Close(); } catch { }
                    }

                    connectedClient = client;
                    connectedStream = client.GetStream();
                    Console.WriteLine($"Клиент подключился: {client.Client.RemoteEndPoint}");

                    _ = Task.Run(() => ReadLoop(client, connectedStream));
                }
                catch (ObjectDisposedException) { break; }
                catch (SocketException) { break; }
                catch (Exception ex)
                {
                    Console.WriteLine($"Accept error: {ex.Message}");
                    await Task.Delay(1000);
                }
            }
        }

        static async Task ReadLoop(TcpClient client, NetworkStream stream)
        {
            var buffer = new byte[8192];
            try
            {
                while (true)
                {
                    int read = await stream.ReadAsync(buffer);
                    if (read == 0)
                    {
                        Console.WriteLine("Клиент закрыл соединение");
                        break;
                    }

                    var text = Encoding.UTF8.GetString(buffer, 0, read);
                    Console.WriteLine($"← {text}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Read error: {ex.Message}");
            }
            finally
            {
                if (ReferenceEquals(connectedClient, client))
                {
                    connectedClient = null;
                    connectedStream = null;
                }
                try { client.Close(); } catch { }
            }
        }

        static string ValidJson(int seq = 0) =>
            $"{{\"module\":\"test\",\"action\":\"ping\",\"time\":\"{DateTime.Now}\"}}";

        static async Task ChangeTarget()
        {
            Console.Write("IP (пусто = Any): ");
            var ipStr = Console.ReadLine();
            Console.Write("Порт: ");
            var p = Console.ReadLine();

            if (!int.TryParse(p, out var nport))
            {
                Console.WriteLine("Неверный порт");
                return;
            }

            IPAddress nip;
            if (string.IsNullOrWhiteSpace(ipStr))
                nip = IPAddress.Any;
            else if (!IPAddress.TryParse(ipStr, out nip!))
            {
                Console.WriteLine("Неверный IP");
                return;
            }

            listener?.Stop();
            try { connectedClient?.Close(); } catch { }
            connectedClient = null;
            connectedStream = null;

            listenIp = nip;
            listenPort = nport;

            StartListener();
            Console.WriteLine($"Теперь слушаю: {listenIp}:{listenPort}");
            await Task.CompletedTask;
        }

        static async Task SendJson(string payload)
        {
            var preview = payload.Length > 120 ? payload[..120] + "..." : payload;
            Console.WriteLine($"→ [{payload.Length} байт] {preview}");

            var stream = connectedStream;
            if (stream == null)
            {
                Console.WriteLine("✗ Нет подключённого клиента");
                Console.WriteLine();
                return;
            }

            try
            {
                var bytes = Encoding.UTF8.GetBytes(payload);
                await stream.WriteAsync(bytes);
                await stream.FlushAsync();
                Console.WriteLine("Отправлено");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ {ex.Message}");
                connectedClient?.Close();
                connectedClient = null;
                connectedStream = null;
            }

            Console.WriteLine();
        }
    }
}