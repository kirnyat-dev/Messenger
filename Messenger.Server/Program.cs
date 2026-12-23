using System.Text;
using Messenger.Server.Data;

namespace Messenger.Server
{
    public class Program
    {
        public const int Port = 5000;
        public const int UdpPort = 5001;
        public const int MessengerUdpPort = 5082;
        public const int HttpPort = 5080;
        public const int MessengerTcpPort = 5081;

        public static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;

            if (args.Length == 0)
            {
                PrintHelp();
                return;
            }

            string mode = args[0];

            if (mode == "server")
            {
                await EchoServer.RunAsync();
            }
            else if (mode == "client" && args.Length >= 2)
            {
                await EchoClient.RunAsync(args[1]);
            }
            else if (mode == "chat-server")
            {
                await ChatServer.RunAsync();
            }
            else if (mode == "chat-client" && args.Length >= 3)
            {
                await ChatClient.RunAsync(args[1], args[2]);
            }
            else if (mode == "discover-server" && args.Length >= 2)
            {
                await DiscoveryServer.RunAsync(args[1], UdpPort, Port);
            }
            else if (mode == "discover-client")
            {
                await DiscoveryClient.RunAsync(UdpPort);
            }
            else if (mode == "presence-server")
            {
                await PresenceServer.RunAsync();
            }
            else if (mode == "presence-client" && args.Length >= 3)
            {
                await PresenceClient.RunAsync(args[1], args[2], UdpPort);
            }
            else if (mode == "db-demo")
            {
                await DbDemo.RunAsync();
            }
            else if (mode == "http-server")
            {
                string prefix = "http://localhost:" + HttpPort + "/";
                if (args.Length >= 2 && args[1] == "all")
                {
                    prefix = "http://+:" + HttpPort + "/";
                }
                using CancellationTokenSource cts = CreateCtrlCSource();
                await MessengerServer.RunAsync("Messenger", prefix, true, cts.Token);
            }
            else if (mode == "http-client")
            {
                string host = "localhost";
                if (args.Length >= 2)
                {
                    host = args[1];
                }
                await HttpConsoleClient.RunAsync(host);
            }
            else if (mode == "messenger-server" && args.Length >= 2)
            {
                string prefix = "http://localhost:" + HttpPort + "/";
                if (args.Length >= 3 && args[2] == "all")
                {
                    prefix = "http://+:" + HttpPort + "/";
                }
                using CancellationTokenSource cts = CreateCtrlCSource();
                await MessengerServer.RunAsync(args[1], prefix, false, cts.Token);
            }
            else if (mode == "messenger-client")
            {
                string? host = null;
                if (args.Length >= 2)
                {
                    host = args[1];
                }
                await MessengerClient.RunAsync(host);
            }
            else if (mode == "flood-receiver")
            {
                int bufferSize = 0;
                if (args.Length >= 2)
                {
                    bufferSize = int.Parse(args[1]);
                }
                await Flood.ReceiverAsync(bufferSize);
            }
            else if (mode == "flood-sender" && args.Length >= 3)
            {
                bool useDelay = args.Length >= 4 && args[3] == "delay";
                await Flood.SenderAsync(args[1], int.Parse(args[2]), useDelay);
            }
            else if (mode == "reliable-receiver")
            {
                int lossPercent = 0;
                if (args.Length >= 2)
                {
                    lossPercent = int.Parse(args[1]);
                }
                await Reliable.ReceiverAsync(lossPercent);
            }
            else if (mode == "reliable-sender" && args.Length >= 2)
            {
                await Reliable.SenderAsync(args[1]);
            }
            else
            {
                PrintHelp();
            }
        }

        private static CancellationTokenSource CreateCtrlCSource()
        {
            CancellationTokenSource cts = new CancellationTokenSource();

            Console.CancelKeyPress += (sender, e) =>
            {
                e.Cancel = true;
                cts.Cancel();
            };

            return cts;
        }

        private static void PrintHelp()
        {
            Console.WriteLine("Занятие 1:");
            Console.WriteLine("  server | client <host> | chat-server | chat-client <host> <имя>");
            Console.WriteLine("Занятие 2:");
            Console.WriteLine("  discover-server <имя> | discover-client");
            Console.WriteLine("  presence-server | presence-client <host> <имя>");
            Console.WriteLine("  flood-receiver [буфер] | flood-sender <host> <кол-во> [delay]");
            Console.WriteLine("  reliable-receiver [процент_потерь] | reliable-sender <host>");
            Console.WriteLine("Занятие 3-5:");
            Console.WriteLine("  http-server [all]        - только HTTP API (порт 5080)");
            Console.WriteLine("  http-client [host]       - консольный клиент HTTP API");
            Console.WriteLine("  db-demo                  - меню проверки EF Core (lesson4.db)");
            Console.WriteLine("Занятие 6 - сервер мессенджера:");
            Console.WriteLine("  messenger-server <имя> [all]   - HTTP 5080 + TCP 5081 + UDP 5082");
            Console.WriteLine("  messenger-client [host]        - консольный клиент (без host - поиск по UDP)");
        }
    }
}
