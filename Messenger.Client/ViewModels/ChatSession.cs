using Messenger.ClientCore;
using Messenger.Shared;

namespace Messenger.Client.ViewModels
{
    public class ChatSession
    {
        public ApiClient Api { get; }
        public UserDto User { get; }
        public string Token { get; }
        public string Host { get; }
        public int HttpPort { get; }
        public int TcpPort { get; }

        public ChatSession(ApiClient api, UserDto user, string token, string host, int httpPort, int tcpPort)
        {
            Api = api;
            User = user;
            Token = token;
            Host = host;
            HttpPort = httpPort;
            TcpPort = tcpPort;
        }
    }
}
