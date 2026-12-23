using System.Collections.Concurrent;
using Messenger.Server.Data;
using Messenger.Shared;
using Microsoft.EntityFrameworkCore;

namespace Messenger.Server.Services
{
    public class PresenceService
    {
        private class PresenceEntry
        {
            public UserDto User = new UserDto();
            public DateTime LastSeenUtc;
        }

        private string connectionString;
        private ConcurrentDictionary<int, PresenceEntry> online = new ConcurrentDictionary<int, PresenceEntry>();
        private TimeSpan timeout = TimeSpan.FromSeconds(10);

        public event Action<PresenceDto>? Changed;

        public PresenceService(string connectionString)
        {
            this.connectionString = connectionString;
        }

        public List<PresenceDto> GetOnline()
        {
            List<PresenceDto> list = new List<PresenceDto>();

            foreach (PresenceEntry entry in online.Values)
            {
                PresenceDto dto = new PresenceDto();
                dto.UserId = entry.User.Id;
                dto.UserName = entry.User.UserName;
                dto.IsOnline = true;
                list.Add(dto);
            }

            return list;
        }

        public bool IsOnline(int userId)
        {
            return online.ContainsKey(userId);
        }

        public void Heartbeat(UserDto user)
        {
            PresenceEntry entry = new PresenceEntry();
            entry.User = user;
            entry.LastSeenUtc = DateTime.UtcNow;

            if (online.TryAdd(user.Id, entry))
            {
                Log.Write("UDP", user.UserName + " в сети");
                Raise(user.Id, user.UserName, true);
            }
            else
            {
                PresenceEntry existing;
                if (online.TryGetValue(user.Id, out existing))
                {
                    existing.LastSeenUtc = DateTime.UtcNow;
                }
            }
        }

        public async Task SetOfflineAsync(int userId)
        {
            PresenceEntry? entry;
            if (online.TryRemove(userId, out entry) == false)
            {
                return;
            }

            Log.Write("UDP", entry.User.UserName + " не в сети");
            Raise(userId, entry.User.UserName, false);

            try
            {
                await SaveLastSeenAsync(userId);
            }
            catch (Exception ex)
            {
                Log.Write("DB", "Не удалось сохранить LastSeenAt: " + ex.Message);
            }
        }

        public async Task RunAsync(CancellationToken ct)
        {
            using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

            try
            {
                while (await timer.WaitForNextTickAsync(ct))
                {
                    foreach (KeyValuePair<int, PresenceEntry> pair in online)
                    {
                        if (DateTime.UtcNow - pair.Value.LastSeenUtc > timeout)
                        {
                            await SetOfflineAsync(pair.Key);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task SaveLastSeenAsync(int userId)
        {
            DateTime? now = DateTime.UtcNow;

            await using MessengerDbContext db = DbFactory.Create(connectionString);
            await db.Users
                .Where(u => u.Id == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastSeenAt, now));
        }

        private void Raise(int userId, string userName, bool isOnline)
        {
            PresenceDto dto = new PresenceDto();
            dto.UserId = userId;
            dto.UserName = userName;
            dto.IsOnline = isOnline;

            Action<PresenceDto>? handler = Changed;
            if (handler != null)
            {
                handler(dto);
            }
        }
    }
}
