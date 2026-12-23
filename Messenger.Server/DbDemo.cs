using Messenger.Server.Data;
using Messenger.Server.Services;
using Messenger.Shared;

namespace Messenger.Server
{
    public static class DbDemo
    {
        private static UserService users = new UserService(DbFactory.DemoConnectionString);
        private static MessageService messages = new MessageService(DbFactory.DemoConnectionString);

        public static async Task RunAsync()
        {
            DbFactory.LogSql = true;

            await using (MessengerDbContext db = DbFactory.Create(DbFactory.DemoConnectionString))
            {
                await db.Database.EnsureCreatedAsync();
            }

            DbFactory.LogSql = false;
            Console.WriteLine("База lesson4.db готова");

            while (true)
            {
                Console.WriteLine();
                Console.WriteLine("1 - зарегистрировать пользователя");
                Console.WriteLine("2 - проверить вход");
                Console.WriteLine("3 - список пользователей");
                Console.WriteLine("4 - отправить сообщение");
                Console.WriteLine("5 - общий чат");
                Console.WriteLine("6 - диалог двух пользователей");
                Console.WriteLine("7 - топ-3 самых активных");
                Console.WriteLine("8 - поиск по тексту");
                Console.WriteLine("9 - сравнить SQL: Include и Select");
                Console.WriteLine("10 - SQL-лог: " + (DbFactory.LogSql ? "включён" : "выключен") + " (переключить)");
                Console.WriteLine("0 - выход");
                Console.Write("> ");

                string? choice = Console.ReadLine();

                if (choice == "0")
                {
                    break;
                }

                try
                {
                    if (choice == "1")
                    {
                        await RegisterAsync();
                    }
                    else if (choice == "2")
                    {
                        await LoginAsync();
                    }
                    else if (choice == "3")
                    {
                        await ShowUsersAsync();
                    }
                    else if (choice == "4")
                    {
                        await SendAsync();
                    }
                    else if (choice == "5")
                    {
                        PrintMessages(await messages.GetCommonAsync(20));
                    }
                    else if (choice == "6")
                    {
                        await ShowDialogAsync();
                    }
                    else if (choice == "7")
                    {
                        await ShowTopAsync();
                    }
                    else if (choice == "8")
                    {
                        await SearchAsync();
                    }
                    else if (choice == "9")
                    {
                        await CompareAsync();
                    }
                    else if (choice == "10")
                    {
                        DbFactory.LogSql = !DbFactory.LogSql;
                    }
                    else
                    {
                        Console.WriteLine("Нет такого пункта меню");
                    }
                }
                catch (ApiException ex)
                {
                    Console.WriteLine("Ошибка: " + ex.Message);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Неожиданная ошибка: " + ex.Message);
                }
            }
        }

        private static async Task RegisterAsync()
        {
            Console.Write("Логин: ");
            string userName = Console.ReadLine() ?? "";
            Console.Write("Пароль: ");
            string password = Console.ReadLine() ?? "";

            UserDto user = await users.RegisterAsync(userName, password);
            Console.WriteLine("Зарегистрирован: " + user.UserName + " (id " + user.Id + ")");
        }

        private static async Task LoginAsync()
        {
            Console.Write("Логин: ");
            string userName = Console.ReadLine() ?? "";
            Console.Write("Пароль: ");
            string password = Console.ReadLine() ?? "";

            UserDto? user = await users.LoginAsync(userName, password);

            if (user == null)
            {
                Console.WriteLine("Неверный логин или пароль");
            }
            else
            {
                Console.WriteLine("Вход выполнен: " + user.UserName + " (id " + user.Id + ")");
            }
        }

        private static async Task ShowUsersAsync()
        {
            List<UserDto> list = await users.GetAllAsync();

            if (list.Count == 0)
            {
                Console.WriteLine("Пользователей нет");
                return;
            }

            foreach (UserDto user in list)
            {
                Console.WriteLine(user.Id + ". " + user.UserName);
            }
        }

        private static async Task SendAsync()
        {
            int? senderId = ReadInt("id отправителя: ");
            if (senderId == null)
            {
                Console.WriteLine("Нужно число");
                return;
            }

            Console.Write("id получателя (Enter - в общий чат): ");
            string recipientText = Console.ReadLine() ?? "";
            int? recipientId = null;
            if (recipientText != "")
            {
                int value;
                if (int.TryParse(recipientText, out value) == false)
                {
                    Console.WriteLine("Нужно число");
                    return;
                }
                recipientId = value;
            }

            Console.Write("Текст: ");
            string text = Console.ReadLine() ?? "";

            await messages.SendAsync(senderId.Value, recipientId, text);
            Console.WriteLine("Отправлено");
        }

        private static async Task ShowDialogAsync()
        {
            int? a = ReadInt("id первого: ");
            int? b = ReadInt("id второго: ");

            if (a == null || b == null)
            {
                Console.WriteLine("Нужны числа");
                return;
            }

            Console.Write("Показать сообщения с id меньше (Enter - последние): ");
            string beforeText = Console.ReadLine() ?? "";
            int? beforeId = null;
            if (beforeText != "")
            {
                int value;
                if (int.TryParse(beforeText, out value))
                {
                    beforeId = value;
                }
            }

            PrintMessages(await messages.GetDialogAsync(a.Value, b.Value, 5, beforeId));
        }

        private static async Task ShowTopAsync()
        {
            List<UserStatDto> top = await messages.GetTopUsersAsync(3);

            if (top.Count == 0)
            {
                Console.WriteLine("Пользователей нет");
                return;
            }

            foreach (UserStatDto stat in top)
            {
                Console.WriteLine(stat.UserName + ": " + stat.MessageCount);
            }
        }

        private static async Task SearchAsync()
        {
            int? userId = ReadInt("Ваш id: ");
            if (userId == null)
            {
                Console.WriteLine("Нужно число");
                return;
            }

            Console.Write("Искать: ");
            string text = Console.ReadLine() ?? "";

            PrintMessages(await messages.SearchAsync(userId.Value, text, 20));
        }

        private static async Task CompareAsync()
        {
            bool old = DbFactory.LogSql;
            DbFactory.LogSql = true;

            Console.WriteLine("----- Include -----");
            await messages.GetCommonWithIncludeAsync(10);

            Console.WriteLine("----- Select (проекция) -----");
            await messages.GetCommonAsync(10);

            DbFactory.LogSql = old;
        }

        private static int? ReadInt(string prompt)
        {
            Console.Write(prompt);
            int value;
            if (int.TryParse(Console.ReadLine(), out value))
            {
                return value;
            }

            return null;
        }

        private static void PrintMessages(List<MessageDto> list)
        {
            if (list.Count == 0)
            {
                Console.WriteLine("Сообщений нет");
                return;
            }

            foreach (MessageDto m in list)
            {
                string who = m.SenderName;
                if (m.RecipientId != null)
                {
                    who = who + " -> id " + m.RecipientId;
                }

                Console.WriteLine("#" + m.Id + " [" + m.SentAt.ToLocalTime().ToString("dd.MM HH:mm") + "] " + who + ": " + m.Text);
            }
        }
    }
}
