using System.Net.Sockets;
using System.Text;

namespace Messenger.ClientCore
{
    public class PresenceHeartbeat
    {
        private CancellationTokenSource? cts;
        private Task? loop;

        public void Start(string host, int udpPort, string token)
        {
            cts = new CancellationTokenSource();
            loop = RunAsync(host, udpPort, token, cts.Token);
        }

        public async Task StopAsync()
        {
            if (cts != null)
            {
                cts.Cancel();
            }

            if (loop != null)
            {
                await loop;
            }

            cts = null;
            loop = null;
        }

        private static async Task RunAsync(string host, int udpPort, string token, CancellationToken ct)
        {
            byte[] data = Encoding.UTF8.GetBytes("MINIMSG ALIVE " + token);

            using UdpClient udp = new UdpClient();

            try
            {
                udp.Connect(host, udpPort);
            }
            catch (Exception)
            {
                return;
            }

            while (ct.IsCancellationRequested == false)
            {
                try
                {
                    await udp.SendAsync(data, data.Length);
                }
                catch (Exception)
                {
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), ct);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }
}
