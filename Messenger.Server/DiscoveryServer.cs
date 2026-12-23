using System.Net.Sockets;
using System.Text;

namespace Messenger.Server
{
    public static class DiscoveryServer
    {
        public static async Task RunAsync(string name, int udpPort, int tcpPort)
        {
            using UdpClient udp = new UdpClient(udpPort);
            Console.WriteLine("Сервер поиска '" + name + "' слушает UDP " + udpPort);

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

                string text = Encoding.UTF8.GetString(r.Buffer);

                if (text != "DISCOVER")
                {
                    Console.WriteLine("Чужая датаграмма от " + r.RemoteEndPoint + " - игнорирую");
                    continue;
                }

                Console.WriteLine("DISCOVER от " + r.RemoteEndPoint);
                byte[] answer = Encoding.UTF8.GetBytes("HERE|" + name + "|" + tcpPort);
                await udp.SendAsync(answer, answer.Length, r.RemoteEndPoint);
            }
        }
    }
}
