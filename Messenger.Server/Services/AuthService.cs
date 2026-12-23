using System.Collections.Concurrent;
using System.Security.Cryptography;
using Messenger.Server.Data;
using Messenger.Shared;
using Microsoft.EntityFrameworkCore;

namespace Messenger.Server.Services
{
    public class AuthService
    {
        private class CachedSession
        {
            public UserDto User = new UserDto();
            public DateTime ExpiresAt;
        }

        private static TimeSpan sessionLifetime = TimeSpan.FromDays(7);

        private string connectionString;
        private UserService users;
        private ConcurrentDictionary<string, CachedSession> cache = new ConcurrentDictionary<string, CachedSession>();

        public AuthService(string connectionString, UserService users)
        {
            this.connectionString = connectionString;
            this.users = users;
        }

        public async Task<UserDto> RegisterAsync(RegisterRequest request)
        {
            return await users.RegisterAsync(request.UserName, request.Password);
        }

        public async Task<LoginResponse> LoginAsync(LoginRequest request)
        {
            UserDto? user = await users.LoginAsync(request.UserName, request.Password);

            if (user == null)
            {
                throw new ApiException(401, "Неверный логин или пароль");
            }

            DateTime now = DateTime.UtcNow;

            Session session = new Session();
            session.Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            session.UserId = user.Id;
            session.CreatedAt = now;
            session.ExpiresAt = now + sessionLifetime;

            await using MessengerDbContext db = DbFactory.Create(connectionString);
            db.Sessions.Add(session);
            await db.SaveChangesAsync();

            CachedSession cached = new CachedSession();
            cached.User = user;
            cached.ExpiresAt = session.ExpiresAt;
            cache[session.Token] = cached;

            LoginResponse response = new LoginResponse();
            response.Token = session.Token;
            response.User = user;
            return response;
        }

        public async Task LogoutAsync(string token)
        {
            cache.TryRemove(token, out _);

            await using MessengerDbContext db = DbFactory.Create(connectionString);
            await db.Sessions.Where(s => s.Token == token).ExecuteDeleteAsync();
        }

        public async Task<UserDto?> ValidateTokenAsync(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return null;
            }

            CachedSession? cached;
            if (cache.TryGetValue(token, out cached))
            {
                if (cached.ExpiresAt > DateTime.UtcNow)
                {
                    return cached.User;
                }

                cache.TryRemove(token, out _);
                return null;
            }

            await using MessengerDbContext db = DbFactory.Create(connectionString);

            Session? session = await db.Sessions
                .AsNoTracking()
                .Include(s => s.User)
                .FirstOrDefaultAsync(s => s.Token == token && s.ExpiresAt > DateTime.UtcNow);

            if (session == null)
            {
                return null;
            }

            UserDto user = new UserDto();
            user.Id = session.User.Id;
            user.UserName = session.User.UserName;

            CachedSession fresh = new CachedSession();
            fresh.User = user;
            fresh.ExpiresAt = session.ExpiresAt;
            cache[token] = fresh;

            return user;
        }

        public void ForgetUser(int userId)
        {
            foreach (KeyValuePair<string, CachedSession> pair in cache)
            {
                if (pair.Value.User.Id == userId)
                {
                    cache.TryRemove(pair.Key, out _);
                }
            }
        }
    }
}
