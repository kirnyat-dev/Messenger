using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Messenger.Server.Data;
using Messenger.Shared;
using Microsoft.EntityFrameworkCore;

namespace Messenger.Server.Services
{
    public class UserService
    {
        private string connectionString;

        public UserService(string connectionString)
        {
            this.connectionString = connectionString;
        }

        public async Task<UserDto> RegisterAsync(string userName, string password)
        {
            userName = (userName ?? "").Trim();
            password = password ?? "";

            if (Regex.IsMatch(userName, "^[\\p{L}\\p{N}_-]{3,32}$") == false)
            {
                throw new ApiException(400, "Логин: от 3 до 32 символов, только буквы, цифры, _ и -");
            }

            if (password.Length < 4)
            {
                throw new ApiException(400, "Пароль: не короче 4 символов");
            }

            await using MessengerDbContext db = DbFactory.Create(connectionString);

            if (await db.Users.AnyAsync(u => u.UserName == userName))
            {
                throw new ApiException(409, "Логин уже занят");
            }

            byte[] salt = RandomNumberGenerator.GetBytes(16);

            User user = new User();
            user.UserName = userName;
            user.PasswordSalt = Convert.ToBase64String(salt);
            user.PasswordHash = Convert.ToBase64String(HashPassword(password, salt));
            user.CreatedAt = DateTime.UtcNow;

            db.Users.Add(user);

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                await using MessengerDbContext check = DbFactory.Create(connectionString);
                if (await check.Users.AnyAsync(u => u.UserName == userName))
                {
                    throw new ApiException(409, "Логин уже занят");
                }

                throw;
            }

            UserDto dto = new UserDto();
            dto.Id = user.Id;
            dto.UserName = user.UserName;
            return dto;
        }

        public async Task<UserDto?> LoginAsync(string userName, string password)
        {
            userName = (userName ?? "").Trim();
            password = password ?? "";

            await using MessengerDbContext db = DbFactory.Create(connectionString);
            User? user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserName == userName);

            if (user == null)
            {
                return null;
            }

            byte[] salt = Convert.FromBase64String(user.PasswordSalt);
            byte[] expected = Convert.FromBase64String(user.PasswordHash);
            byte[] actual = HashPassword(password, salt);

            if (CryptographicOperations.FixedTimeEquals(actual, expected) == false)
            {
                return null;
            }

            UserDto dto = new UserDto();
            dto.Id = user.Id;
            dto.UserName = user.UserName;
            dto.LastSeenAt = FixUtc(user.LastSeenAt);
            return dto;
        }

        public async Task<List<UserDto>> GetAllAsync(string? search = null)
        {
            await using MessengerDbContext db = DbFactory.Create(connectionString);

            List<UserDto> all = await db.Users
                .AsNoTracking()
                .OrderBy(u => u.UserName)
                .Select(u => new UserDto { Id = u.Id, UserName = u.UserName, LastSeenAt = u.LastSeenAt })
                .ToListAsync();

            List<UserDto> result = new List<UserDto>();
            foreach (UserDto user in all)
            {
                if (string.IsNullOrEmpty(search) == false && user.UserName.Contains(search, StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                user.LastSeenAt = FixUtc(user.LastSeenAt);
                result.Add(user);
            }

            return result;
        }

        public async Task<UserDto?> GetByIdAsync(int id)
        {
            await using MessengerDbContext db = DbFactory.Create(connectionString);

            UserDto? user = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == id)
                .Select(u => new UserDto { Id = u.Id, UserName = u.UserName, LastSeenAt = u.LastSeenAt })
                .FirstOrDefaultAsync();

            if (user != null)
            {
                user.LastSeenAt = FixUtc(user.LastSeenAt);
            }

            return user;
        }

        public async Task<bool> RemoveAsync(int id)
        {
            await using MessengerDbContext db = DbFactory.Create(connectionString);

            User? user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
            if (user == null)
            {
                return false;
            }

            db.Users.Remove(user);

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                throw new ApiException(409, "Нельзя удалить: этому пользователю писали лично");
            }

            return true;
        }

        private static DateTime? FixUtc(DateTime? value)
        {
            if (value == null)
            {
                return null;
            }

            return DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
        }

        private static byte[] HashPassword(string password, byte[] salt)
        {
            return Rfc2898DeriveBytes.Pbkdf2(password, salt, 100000, HashAlgorithmName.SHA256, 32);
        }
    }
}
