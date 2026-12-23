namespace Messenger.ClientCore
{
    public class ApiError : Exception
    {
        public int StatusCode { get; }

        public ApiError(string message, int statusCode = 0) : base(message)
        {
            StatusCode = statusCode;
        }
    }

    public static class Defaults
    {
        public const int HttpPort = 5080;
        public const int TcpPort = 5081;
        public const int UdpPort = 5082;
    }
}
