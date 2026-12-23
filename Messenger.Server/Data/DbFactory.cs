using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Logging;

namespace Messenger.Server.Data
{
    public static class DbFactory
    {
        public const string ConnectionString = "Data Source=messenger.db";
        public const string DemoConnectionString = "Data Source=lesson4.db";

        public static bool LogSql = false;

        public static MessengerDbContext Create(string connectionString)
        {
            DbContextOptionsBuilder<MessengerDbContext> builder = new DbContextOptionsBuilder<MessengerDbContext>();
            builder.UseSqlite(connectionString);

            if (LogSql)
            {
                builder.LogTo(Console.WriteLine, LogLevel.Information);
            }

            return new MessengerDbContext(builder.Options);
        }

        public static async Task MigrateAsync()
        {
            await using MessengerDbContext db = Create(ConnectionString);

            List<string> pending = (await db.Database.GetPendingMigrationsAsync()).ToList();

            if (pending.Count == 0)
            {
                Log.Write("DB", "Неприменённых миграций нет");
            }
            else
            {
                Log.Write("DB", "Неприменённые миграции:");
                foreach (string name in pending)
                {
                    Log.Write("DB", "  " + name);
                }
            }

            await db.Database.MigrateAsync();
            Log.Write("DB", "База данных готова");
        }
    }

    public class DesignTimeFactory : IDesignTimeDbContextFactory<MessengerDbContext>
    {
        public MessengerDbContext CreateDbContext(string[] args)
        {
            return DbFactory.Create(DbFactory.ConnectionString);
        }
    }
}
