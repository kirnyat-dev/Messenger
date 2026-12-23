using System.Net.Sockets;
using System.Text;
using Messenger.Server.Services;
using Messenger.Shared;

namespace Messenger.Server
{
    public class UdpServer
    {
        private AuthService auth;
        private PresenceService presence;
        private string serverName;
        private int udpPort;
        private int tcpPort;
        private int httpPort;

        public UdpServer(AuthService auth, PresenceService presence, string serverName, int udpPort, int tcpPort, int httpPort)
        {
            this.auth = auth;
            this.presence = presence;
            this.serverName = serverName;
            this.udpPort = udpPort;
            this.tcpPort = tcpPort;
            this.httpPort = httpPort;
        }

        public async Task RunAsync(CancellationToken ct)
        {
            using UdpClient udp = new UdpClient(udpPort);
            Log.Write("UDP", "Слушаю порт " + udpPort);

            while (ct.IsCancellationRequested == false)
            {
                UdpReceiveResult r;
                try
                {
                    r = await udp.ReceiveAsync(ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (SocketException)
                {
                    continue;
                }

                try
                {
                    await HandleDatagramAsync(udp, r);
                }
                catch (Exception ex)
                {
                    Log.Write("UDP", "Ошибка обработки датаграммы: " + ex.Message);
                }
            }
        }

        private async Task HandleDatagramAsync(UdpClient udp, UdpReceiveResult r)
        {
            string text = Encoding.UTF8.GetString(r.Buffer).Trim();
            string[] parts = text.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length < 2 || parts[0] != "MINIMSG")
            {
                return;
            }

            if (parts[1] == "DISCOVER")
            {
                string answer = "MINIMSG HERE " + serverName + "|" + httpPort + "|" + tcpPort;
                byte[] data = Encoding.UTF8.GetBytes(answer);
                await udp.SendAsync(data, data.Length, r.RemoteEndPoint);
                Log.Write("UDP", "DISCOVER от " + r.RemoteEndPoint);
            }
            else if (parts[1] == "ALIVE" && parts.Length == 3)
            {
                UserDto? user = await auth.ValidateTokenAsync(parts[2]);

                if (user != null)
                {
                    presence.Heartbeat(user);
                }
            }
        }
    }
}
