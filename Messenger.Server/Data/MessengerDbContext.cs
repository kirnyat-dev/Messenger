using Microsoft.EntityFrameworkCore;

namespace Messenger.Server.Data
{
    public class MessengerDbContext : DbContext
    {
        public MessengerDbContext(DbContextOptions<MessengerDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<Message> Messages => Set<Message>();
        public DbSet<Session> Sessions => Set<Session>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<User>(u =>
            {
                u.Property(x => x.UserName).IsRequired().HasMaxLength(32).UseCollation("NOCASE");
                u.HasIndex(x => x.UserName).IsUnique();
                u.Property(x => x.PasswordHash).IsRequired();
                u.Property(x => x.PasswordSalt).IsRequired();
            });

            modelBuilder.Entity<Message>(m =>
            {
                m.Property(x => x.Text).IsRequired().HasMaxLength(2000);

                m.HasOne(x => x.Sender)
                    .WithMany(u => u.SentMessages)
                    .HasForeignKey(x => x.SenderId)
                    .OnDelete(DeleteBehavior.Cascade);

                m.HasOne(x => x.Recipient)
                    .WithMany()
                    .HasForeignKey(x => x.RecipientId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Session>(s =>
            {
                s.Property(x => x.Token).IsRequired().HasMaxLength(64);
                s.HasIndex(x => x.Token).IsUnique();
                s.HasOne(x => x.User)
                    .WithMany(x => x.Sessions)
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
