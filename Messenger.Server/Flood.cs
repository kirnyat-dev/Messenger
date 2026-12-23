using System.Buffers.Binary;
using System.Net.Sockets;

namespace Messenger.Server
{
    public static class Flood
    {
        public static async Task ReceiverAsync(int bufferSize)
        {
            using UdpClient udp = new UdpClient(Program.UdpPort);

            if (bufferSize > 0)
            {
                udp.Client.ReceiveBufferSize = bufferSize;
            }

            Console.WriteLine("Жду датаграммы. Приёмный буфер: " + udp.Client.ReceiveBufferSize + " байт");

            int received = 0;
            int total = 0;

            while (true)
            {
                CancellationTokenSource cts = new CancellationTokenSource();
                if (received > 0)
                {
                    cts.CancelAfter(2000);
                }

                UdpReceiveResult r;
                try
                {
                    r = await udp.ReceiveAsync(cts.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (SocketException)
                {
                    continue;
                }
                finally
                {
                    cts.Dispose();
                }

                if (r.Buffer.Length < 8)
                {
                    continue;
                }

                total = BinaryPrimitives.ReadInt32BigEndian(r.Buffer.AsSpan(4));
                received++;
            }

            int lost = total - received;
            double percent = 100.0 * lost / total;
            Console.WriteLine("Отправлено: " + total + ", получено: " + received + ", потеряно: " + lost + " (" + percent.ToString("F2") + "%)");
        }

        public static async Task SenderAsync(string host, int count, bool useDelay)
        {
            using UdpClient udp = new UdpClient();
            udp.Connect(host, Program.UdpPort);

            byte[] data = new byte[100];

            for (int i = 0; i < count; i++)
            {
                BinaryPrimitives.WriteInt32BigEndian(data, i);
                BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(4), count);
                await udp.SendAsync(data, data.Length);

                if (useDelay)
                {
                    await Task.Delay(0);
                }
            }

            Console.WriteLine("Отправлено " + count + " датаграмм");
        }
    }
}
