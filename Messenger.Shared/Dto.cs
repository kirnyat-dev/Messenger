namespace Messenger.Shared
{
    public class RegisterRequest
    {
        public string UserName { get; set; } = "";
        public string Password { get; set; } = "";
    }

    public class LoginRequest
    {
        public string UserName { get; set; } = "";
        public string Password { get; set; } = "";
    }

    public class UserDto
    {
        public int Id { get; set; }
        public string UserName { get; set; } = "";
        public bool IsOnline { get; set; }
        public DateTime? LastSeenAt { get; set; }
    }

    public class LoginResponse
    {
        public string Token { get; set; } = "";
        public UserDto User { get; set; } = new UserDto();
    }

    public class ErrorDto
    {
        public string Error { get; set; } = "";
    }

    public class SendMessageRequest
    {
        public string Text { get; set; } = "";
        public int? RecipientId { get; set; }
    }

    public class MessageDto
    {
        public int Id { get; set; }
        public int SenderId { get; set; }
        public string SenderName { get; set; } = "";
        public int? RecipientId { get; set; }
        public string Text { get; set; } = "";
        public DateTime SentAt { get; set; }
    }

    public class UserStatDto
    {
        public string UserName { get; set; } = "";
        public int MessageCount { get; set; }
    }

    public class AuthRequest
    {
        public string Token { get; set; } = "";
    }

    public class PresenceDto
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = "";
        public bool IsOnline { get; set; }
        public DateTime? LastSeenAt { get; set; }
    }

    public class TypingRequest
    {
        public int? RecipientId { get; set; }
    }

    public class TypingDto
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = "";
        public int? RecipientId { get; set; }
    }

    public class HealthDto
    {
        public string Name { get; set; } = "";
        public int HttpPort { get; set; }
        public int TcpPort { get; set; }
        public int UdpPort { get; set; }
    }
}
