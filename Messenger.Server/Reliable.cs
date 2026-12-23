using System.Net.Sockets;
using System.Text;

namespace Messenger.Server
{
    public static class Reliable
    {
        public static async Task ReceiverAsync(int lossPercent)
        {
            using UdpClient udp = new UdpClient(Program.UdpPort);
            Console.WriteLine("Надёжный приёмник на UDP " + Program.UdpPort + ", искусственные потери " + lossPercent + "%");

            HashSet<string> seen = new HashSet<string>();
            Random random = new Random();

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

                if (random.Next(100) < lossPercent)
                {
                    Console.WriteLine("(датаграмма 'потерялась')");
                    continue;
                }

                string text = Encoding.UTF8.GetString(r.Buffer);
                string[] parts = text.Split('|', 3);

                if (parts.Length != 3 || parts[0] != "MSG")
                {
                    continue;
                }

                string number = parts[1];
                byte[] ack = Encoding.UTF8.GetBytes("ACK|" + number);
                await udp.SendAsync(ack, ack.Length, r.RemoteEndPoint);

                string key = r.RemoteEndPoint + "#" + number;
                if (seen.Add(key))
                {
                    Console.WriteLine("Сообщение " + number + ": " + parts[2]);
                }
                else
                {
                    Console.WriteLine("Дубль сообщения " + number + " - ACK отправлен повторно");
                }
            }
        }

        public static async Task SenderAsync(string host)
        {
            using UdpClient udp = new UdpClient();
            udp.Connect(host, Program.UdpPort);

            int number = 0;
            Console.WriteLine("Вводите сообщения. Пустая строка - выход.");

            while (true)
            {
                string? text = Console.ReadLine();
                if (string.IsNullOrEmpty(text))
                {
                    break;
                }

                number++;
                byte[] data = Encoding.UTF8.GetBytes("MSG|" + number + "|" + text);
                bool delivered = false;

                for (int attempt = 1; attempt <= 5; attempt++)
                {
                    try
                    {
                        await udp.SendAsync(data, data.Length);
                    }
                    catch (SocketException)
                    {
                    }

                    delivered = await WaitAckAsync(udp, number);

                    if (delivered)
                    {
                        Console.WriteLine("Доставлено с попытки " + attempt);
                        break;
                    }

                    Console.WriteLine("Нет ACK, попытка " + attempt + " из 5");
                }

                if (delivered == false)
                {
                    Console.WriteLine("Не доставлено после 5 попыток");
                }
            }
        }

        private static async Task<bool> WaitAckAsync(UdpClient udp, int number)
        {
            using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));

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
                        await Task.Delay(1000, cts.Token);
                        continue;
                    }

                    string text = Encoding.UTF8.GetString(r.Buffer);
                    if (text == "ACK|" + number)
                    {
                        return true;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }
    }
}
