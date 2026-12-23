using System.Net.Sockets;
using Messenger.Shared;

namespace Messenger.Server
{
    public static class ChatClient
    {
        private static bool exiting = false;

        public static async Task RunAsync(string host, string name, int port = Program.Port)
        {
            TcpClient client = new TcpClient();

            try
            {
                await client.ConnectAsync(host, port);
            }
            catch (SocketException ex)
            {
                Console.WriteLine("Не удалось подключиться: " + ex.Message);
                return;
            }

            NetworkStream stream = client.GetStream();

            await FrameIO.WriteFrameAsync(stream, name);
            Console.WriteLine("Вы в чате как " + name + ". Пустая строка - выход.");

            Task receiving = ReceiveLoopAsync(stream);

            try
            {
                while (true)
                {
                    string? text = await Task.Run(Console.ReadLine);

                    if (string.IsNullOrEmpty(text))
                    {
                        break;
                    }

                    await FrameIO.WriteFrameAsync(stream, text);
                }
            }
            catch (IOException)
            {
                Console.WriteLine("Связь с сервером потеряна");
            }

            exiting = true;
            client.Close();
        }

        private static async Task ReceiveLoopAsync(NetworkStream stream)
        {
            try
            {
                while (true)
                {
                    string? message = await FrameIO.ReadFrameAsync(stream);

                    if (message == null)
                    {
                        break;
                    }

                    Console.WriteLine(message);
                }
            }
            catch (Exception ex)
            {
                if (exiting == false)
                {
                    Console.WriteLine("Ошибка связи: " + ex.Message);
                }
            }

            if (exiting == false)
            {
                Console.WriteLine("Сервер закрыл соединение");
                Environment.Exit(0);
            }
        }
    }
}
