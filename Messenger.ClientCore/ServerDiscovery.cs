using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Messenger.ClientCore
{
    public class FoundServer
    {
        public string Name { get; set; } = "";
        public string Address { get; set; } = "";
        public int HttpPort { get; set; }
        public int TcpPort { get; set; }

        public string Display
        {
            get { return Name + " — " + Address; }
        }
    }

    public static class ServerDiscovery
    {
        public static async Task<List<FoundServer>> DiscoverAsync(TimeSpan timeout)
        {
            List<FoundServer> servers = new List<FoundServer>();

            using UdpClient udp = new UdpClient();
            udp.EnableBroadcast = true;

            byte[] data = Encoding.UTF8.GetBytes("MINIMSG DISCOVER");
            await TrySendAsync(udp, data, new IPEndPoint(IPAddress.Broadcast, Defaults.UdpPort));
            await TrySendAsync(udp, data, new IPEndPoint(IPAddress.Loopback, Defaults.UdpPort));

            using CancellationTokenSource cts = new CancellationTokenSource(timeout);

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

                    FoundServer? server = Parse(Encoding.UTF8.GetString(r.Buffer), r.RemoteEndPoint.Address);

                    if (server != null && servers.Any(s => s.Address == server.Address) == false)
                    {
                        servers.Add(server);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }

            List<FoundServer> result = new List<FoundServer>();
            foreach (FoundServer server in servers)
            {
                bool isLoopback = server.Address == IPAddress.Loopback.ToString();
                bool hasNetworkTwin = servers.Any(s => s != server
                    && s.Address != IPAddress.Loopback.ToString()
                    && s.Name == server.Name
                    && s.HttpPort == server.HttpPort
                    && s.TcpPort == server.TcpPort);

                if (isLoopback && hasNetworkTwin)
                {
                    continue;
                }

                result.Add(server);
            }

            return result;
        }

        private static FoundServer? Parse(string text, IPAddress address)
        {
            text = text.Trim();

            if (text.StartsWith("MINIMSG HERE ") == false)
            {
                return null;
            }

            string[] parts = text.Substring("MINIMSG HERE ".Length).Split('|');

            int httpPort;
            int tcpPort;
            if (parts.Length < 3
                || int.TryParse(parts[parts.Length - 2], out httpPort) == false
                || int.TryParse(parts[parts.Length - 1], out tcpPort) == false)
            {
                return null;
            }

            FoundServer server = new FoundServer();
            server.Name = parts[0];
            server.Address = address.ToString();
            server.HttpPort = httpPort;
            server.TcpPort = tcpPort;
            return server;
        }

        private static async Task TrySendAsync(UdpClient udp, byte[] data, IPEndPoint target)
        {
            try
            {
                await udp.SendAsync(data, data.Length, target);
            }
            catch (SocketException)
            {
            }
        }
    }
}
