using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace Messenger.Server
{
    public static class PresenceServer
    {
        private static ConcurrentDictionary<string, DateTime> lastSeen = new ConcurrentDictionary<string, DateTime>();
        private static TimeSpan timeout = TimeSpan.FromSeconds(6);

        public static async Task RunAsync()
        {
            using UdpClient udp = new UdpClient(Program.UdpPort);
            Console.WriteLine("Сервер присутствия слушает UDP " + Program.UdpPort);

            _ = CheckLoopAsync();

            while (true)
            {
                UdpReceiveResult r;
                try
                {
                    r = await udp.ReceiveAsync();
                }
                catch (SocketException)
                {
                    continue;
                }

                HandleMessage(Encoding.UTF8.GetString(r.Buffer));
            }
        }

        public static void HandleMessage(string text)
        {
            string[] parts = text.Split('|');

            if (parts.Length != 2 || parts[1].Trim() == "")
            {
                return;
            }

            string name = parts[1].Trim();

            if (parts[0] == "ALIVE")
            {
                bool isNew = lastSeen.ContainsKey(name) == false;
                lastSeen[name] = DateTime.UtcNow;

                if (isNew)
                {
                    Console.WriteLine("[+] " + name + " в сети");
                    PrintOnline();
                }
            }
            else if (parts[0] == "BYE")
            {
                if (lastSeen.TryRemove(name, out _))
                {
                    Console.WriteLine("[-] " + name + " вышел(а)");
                    PrintOnline();
                }
            }
        }

        public static async Task CheckLoopAsync()
        {
            using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

            while (await timer.WaitForNextTickAsync())
            {
                foreach (KeyValuePair<string, DateTime> pair in lastSeen)
                {
                    if (DateTime.UtcNow - pair.Value > timeout)
                    {
                        if (lastSeen.TryRemove(pair.Key, out _))
                        {
                            Console.WriteLine("[-] " + pair.Key + " ушёл(ушла) по таймауту");
                            PrintOnline();
                        }
                    }
                }
            }
        }

        private static void PrintOnline()
        {
            if (lastSeen.IsEmpty)
            {
                Console.WriteLine("    Онлайн: никого");
            }
            else
            {
                Console.WriteLine("    Онлайн: " + string.Join(", ", lastSeen.Keys));
            }
        }
    }
}
