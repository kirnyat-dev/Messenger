using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Messenger.Server
{
    public class ServerInfo
    {
        public string Name = "";
        public IPAddress Address = IPAddress.None;
        public int TcpPort;
    }

    public static class DiscoveryClient
    {
        public static async Task RunAsync(int udpPort)
        {
            Console.WriteLine("Ищу серверы 2 секунды...");
            List<ServerInfo> servers = await FindServersAsync(udpPort);

            if (servers.Count == 0)
            {
                Console.WriteLine("Серверы не найдены");
                return;
            }

            foreach (ServerInfo s in servers)
            {
                Console.WriteLine(s.Name + " — " + s.Address + ", TCP-порт " + s.TcpPort);
            }
        }

        public static async Task<List<ServerInfo>> FindServersAsync(int udpPort)
        {
            List<ServerInfo> servers = new List<ServerInfo>();

            using UdpClient udp = new UdpClient();
            udp.EnableBroadcast = true;

            byte[] data = Encoding.UTF8.GetBytes("DISCOVER");
            await udp.SendAsync(data, data.Length, new IPEndPoint(IPAddress.Broadcast, udpPort));

            using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

            try
            {
                while (true)
                {
                    UdpReceiveResult r;
                    try
                    {
                        r = await udp.ReceiveAsync(cts.Token);
                    }
                    catch (SocketException)
                    {
                        continue;
                    }

                    string text = Encoding.UTF8.GetString(r.Buffer);
                    string[] parts = text.Split('|');

                    if (parts.Length != 3 || parts[0] != "HERE")
                    {
                        continue;
                    }

                    int tcpPort;
                    if (int.TryParse(parts[2], out tcpPort) == false)
                    {
                        continue;
                    }

                    bool alreadyInList = false;
                    foreach (ServerInfo s in servers)
                    {
                        if (s.Address.Equals(r.RemoteEndPoint.Address) && s.Name == parts[1])
                        {
                            alreadyInList = true;
                        }
                    }

                    if (alreadyInList == false)
                    {
                        ServerInfo info = new ServerInfo();
                        info.Name = parts[1];
                        info.Address = r.RemoteEndPoint.Address;
                        info.TcpPort = tcpPort;
                        servers.Add(info);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }

            return servers;
        }
    }
}
