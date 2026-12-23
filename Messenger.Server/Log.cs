namespace Messenger.Server
{
    public static class Log
    {
        public static void Write(string channel, string message)
        {
            Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " [" + channel + "] " + message);
        }
    }
}
