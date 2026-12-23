using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Messenger.Server
{
    public static class EchoServer
    {
        public static async Task RunAsync()
        {
            TcpListener listener = new TcpListener(IPAddress.Any, Program.Port);
            listener.Start();
            Console.WriteLine("Эхо-сервер запущен на порту " + Program.Port);

            while (true)
            {
                TcpClient client = await listener.AcceptTcpClientAsync();
                _ = HandleClientAsync(client);
            }
        }

        private static async Task HandleClientAsync(TcpClient client)
        {
            string who = client.Client.RemoteEndPoint?.ToString() ?? "неизвестно";
            Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " Подключился: " + who);

            try
            {
                NetworkStream stream = client.GetStream();
                StreamReader reader = new StreamReader(stream, Encoding.UTF8);
                StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false));
                writer.AutoFlush = true;

                while (true)
                {
                    string? line = await reader.ReadLineAsync();

                    if (line == null)
                    {
                        break;
                    }

                    Console.WriteLine(who + ": " + line);
                    await writer.WriteLineAsync("echo: " + line);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Обрыв связи с " + who + ": " + ex.Message);
            }
            finally
            {
                client.Close();
                Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " Отключился: " + who);
            }
        }
    }
}
