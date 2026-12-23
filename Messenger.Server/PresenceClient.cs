using System.Net.Sockets;
using System.Text;

namespace Messenger.Server
{
    public static class PresenceClient
    {
        public static async Task RunAsync(string host, string name, int port)
        {
            using UdpClient udp = new UdpClient();
            udp.Connect(host, port);

            CancellationTokenSource cts = new CancellationTokenSource();
            Task beating = HeartbeatLoopAsync(udp, name, cts.Token);

            Console.WriteLine("Отправляю ALIVE каждые 2 секунды. Enter - выход.");
            await Task.Run(Console.ReadLine);

            cts.Cancel();
            await beating;

            await SendAsync(udp, "BYE|" + name);
            Console.WriteLine("Отправлен BYE");
        }

        public static async Task HeartbeatLoopAsync(UdpClient udp, string name, CancellationToken token)
        {
            while (token.IsCancellationRequested == false)
            {
                await SendAsync(udp, "ALIVE|" + name);

                try
                {
                    await Task.Delay(2000, token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        public static async Task SendAsync(UdpClient udp, string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            try
            {
                await udp.SendAsync(data, data.Length);
            }
            catch (SocketException)
            {
            }
        }
    }
}
