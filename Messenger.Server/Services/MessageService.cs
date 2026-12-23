using System.Collections.Concurrent;
using Messenger.Server.Data;
using Messenger.Shared;
using Microsoft.EntityFrameworkCore;

namespace Messenger.Server.Services
{
    public class MessageService
    {
        private string connectionString;
        private ConcurrentDictionary<int, Queue<DateTime>> sendTimes = new ConcurrentDictionary<int, Queue<DateTime>>();

        public MessageService(string connectionString)
        {
            this.connectionString = connectionString;
        }

        public async Task<MessageDto> SaveAsync(UserDto sender, SendMessageRequest request)
        {
            if (IsRateLimited(sender.Id))
            {
                throw new ApiException(429, "Не больше 5 сообщений в секунду");
            }

            return await SendAsync(sender.Id, request.RecipientId, request.Text);
        }

        public async Task<List<MessageDto>> GetHistoryAsync(UserDto current, int? withUserId, int? beforeId, int take)
        {
            if (take < 1)
            {
                take = 50;
            }

            if (take > 100)
            {
                take = 100;
            }

            if (withUserId == null)
            {
                return await GetCommonAsync(take, beforeId);
            }

            return await GetDialogAsync(current.Id, withUserId.Value, take, beforeId);
        }

        public async Task<MessageDto> SendAsync(int senderId, int? recipientId, string text)
        {
            text = (text ?? "").Trim();

            if (text == "")
            {
                throw new ApiException(400, "Пустое сообщение");
            }

            if (text.Length > 2000)
            {
                throw new ApiException(400, "Сообщение не длиннее 2000 символов");
            }

            await using MessengerDbContext db = DbFactory.Create(connectionString);

            string? senderName = await db.Users
                .Where(u => u.Id == senderId)
                .Select(u => u.UserName)
                .FirstOrDefaultAsync();

            if (senderName == null)
            {
                throw new ApiException(404, "Отправитель не найден");
            }

            if (recipientId != null)
            {
                int recipientValue = recipientId.Value;
                bool exists = await db.Users.AnyAsync(u => u.Id == recipientValue);

                if (exists == false)
                {
                    throw new ApiException(404, "Получатель не найден");
                }
            }

            Message message = new Message();
            message.SenderId = senderId;
            message.RecipientId = recipientId;
            message.Text = text;
            message.SentAt = DateTime.UtcNow;

            db.Messages.Add(message);
            await db.SaveChangesAsync();

            MessageDto dto = new MessageDto();
            dto.Id = message.Id;
            dto.SenderId = senderId;
            dto.SenderName = senderName;
            dto.RecipientId = recipientId;
            dto.Text = text;
            dto.SentAt = message.SentAt;
            return dto;
        }

        public async Task<List<MessageDto>> GetCommonAsync(int take, int? beforeId = null)
        {
            await using MessengerDbContext db = DbFactory.Create(connectionString);

            IQueryable<Message> query = db.Messages
                .AsNoTracking()
                .Where(m => m.RecipientId == null);

            if (beforeId != null)
            {
                int beforeValue = beforeId.Value;
                query = query.Where(m => m.Id < beforeValue);
            }

            query = query.OrderByDescending(m => m.Id).Take(take);

            return await ToListAsync(query);
        }

        public async Task<List<MessageDto>> GetCommonWithIncludeAsync(int take)
        {
            await using MessengerDbContext db = DbFactory.Create(connectionString);

            List<Message> messages = await db.Messages
                .AsNoTracking()
                .Include(m => m.Sender)
                .Where(m => m.RecipientId == null)
                .OrderByDescending(m => m.Id)
                .Take(take)
                .ToListAsync();

            messages.Reverse();

            List<MessageDto> result = new List<MessageDto>();
            foreach (Message m in messages)
            {
                MessageDto dto = new MessageDto();
                dto.Id = m.Id;
                dto.SenderId = m.SenderId;
                dto.SenderName = m.Sender.UserName;
                dto.RecipientId = m.RecipientId;
                dto.Text = m.Text;
                dto.SentAt = DateTime.SpecifyKind(m.SentAt, DateTimeKind.Utc);
                result.Add(dto);
            }

            return result;
        }

        public async Task<List<MessageDto>> GetDialogAsync(int userA, int userB, int take, int? beforeId = null)
        {
            await using MessengerDbContext db = DbFactory.Create(connectionString);

            IQueryable<Message> query = db.Messages
                .AsNoTracking()
                .Where(m => (m.SenderId == userA && m.RecipientId == userB) || (m.SenderId == userB && m.RecipientId == userA));

            if (beforeId != null)
            {
                int beforeValue = beforeId.Value;
                query = query.Where(m => m.Id < beforeValue);
            }

            query = query.OrderByDescending(m => m.Id).Take(take);

            return await ToListAsync(query);
        }

        public async Task<List<UserStatDto>> GetTopUsersAsync(int count)
        {
            await using MessengerDbContext db = DbFactory.Create(connectionString);

            return await db.Users
                .AsNoTracking()
                .Select(u => new UserStatDto { UserName = u.UserName, MessageCount = u.SentMessages.Count })
                .OrderByDescending(x => x.MessageCount)
                .ThenBy(x => x.UserName)
                .Take(count)
                .ToListAsync();
        }

        public async Task<List<MessageDto>> SearchAsync(int userId, string text, int take)
        {
            await using MessengerDbContext db = DbFactory.Create(connectionString);

            string pattern = "%" + text + "%";

            IQueryable<Message> query = db.Messages
                .AsNoTracking()
                .Where(m => m.RecipientId == null || m.SenderId == userId || m.RecipientId == userId)
                .Where(m => EF.Functions.Like(m.Text, pattern))
                .OrderByDescending(m => m.Id)
                .Take(take);

            return await ToListAsync(query);
        }

        private static async Task<List<MessageDto>> ToListAsync(IQueryable<Message> query)
        {
            List<MessageDto> list = await query.Select(m => new MessageDto
            {
                Id = m.Id,
                SenderId = m.SenderId,
                SenderName = m.Sender.UserName,
                RecipientId = m.RecipientId,
                Text = m.Text,
                SentAt = m.SentAt
            }).ToListAsync();

            foreach (MessageDto dto in list)
            {
                dto.SentAt = DateTime.SpecifyKind(dto.SentAt, DateTimeKind.Utc);
            }

            list.Reverse();
            return list;
        }

        private bool IsRateLimited(int userId)
        {
            Queue<DateTime> queue = sendTimes.GetOrAdd(userId, id => new Queue<DateTime>());

            lock (queue)
            {
                DateTime now = DateTime.UtcNow;

                while (queue.Count > 0 && now - queue.Peek() > TimeSpan.FromSeconds(1))
                {
                    queue.Dequeue();
                }

                if (queue.Count >= 5)
                {
                    return true;
                }

                queue.Enqueue(now);
                return false;
            }
        }
    }
}
