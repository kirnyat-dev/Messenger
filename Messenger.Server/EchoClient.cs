using System.Net.Sockets;
using System.Text;

namespace Messenger.Server
{
    public static class EchoClient
    {
        public static async Task RunAsync(string host)
        {
            TcpClient client = new TcpClient();

            try
            {
                await client.ConnectAsync(host, Program.Port);
            }
            catch (SocketException ex)
            {
                Console.WriteLine("Не удалось подключиться: " + ex.Message);
                return;
            }

            Console.WriteLine("Подключено к " + host + ". Пустая строка - выход.");

            NetworkStream stream = client.GetStream();
            StreamReader reader = new StreamReader(stream, Encoding.UTF8);
            StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.AutoFlush = true;

            try
            {
                while (true)
                {
                    Console.Write("> ");
                    string? text = Console.ReadLine();

                    if (string.IsNullOrEmpty(text))
                    {
                        break;
                    }

                    await writer.WriteLineAsync(text);

                    string? answer = await reader.ReadLineAsync();
                    if (answer == null)
                    {
                        Console.WriteLine("Сервер закрыл соединение");
                        break;
                    }

                    Console.WriteLine(answer);
                }
            }
            catch (IOException ex)
            {
                Console.WriteLine("Связь оборвалась: " + ex.Message);
            }
            finally
            {
                client.Close();
            }
        }
    }
}
