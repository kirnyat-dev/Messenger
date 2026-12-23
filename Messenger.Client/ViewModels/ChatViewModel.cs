using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;
using Messenger.Client.Mvvm;
using Messenger.ClientCore;
using Messenger.Shared;

namespace Messenger.Client.ViewModels
{
    public class ChatViewModel : ObservableObject
    {
        private ChatSession session;
        private ApiClient api;
        private UserDto me;
        private ChatConnection connection = new ChatConnection();
        private PresenceHeartbeat heartbeat = new PresenceHeartbeat();
        private Dispatcher dispatcher;
        private DispatcherTimer typingTimer = new DispatcherTimer();
        private DateTime lastTypingSent = DateTime.MinValue;

        private bool closing = false;
        private bool connecting = false;
        private bool sessionExpired = false;

        private ConversationItem general = new ConversationItem(null, "Общий чат");
        private ConversationItem? selected;
        private string inputText = "";
        private string statusText = "";
        private string typingText = "";
        private bool isConnected = false;

        public ObservableCollection<ConversationItem> Conversations { get; } = new ObservableCollection<ConversationItem>();

        public ICommand SendCommand { get; }
        public ICommand LoadOlderCommand { get; }

        public event Action? ScrollToEndRequested;
        public event Action? IncomingMessage;

        public ChatViewModel(ChatSession session)
        {
            this.session = session;
            api = session.Api;
            me = session.User;
            dispatcher = Dispatcher.CurrentDispatcher;

            Conversations.Add(general);

            SendCommand = new AsyncRelayCommand(SendAsync, CanSend);
            LoadOlderCommand = new AsyncRelayCommand(LoadOlderAsync);

            typingTimer.Interval = TimeSpan.FromSeconds(3);
            typingTimer.Tick += OnTypingTimerTick;

            connection.MessageReceived += m => dispatcher.InvokeAsync(() => OnMessage(m));
            connection.PresenceChanged += p => dispatcher.InvokeAsync(() => OnPresence(p));
            connection.TypingReceived += t => dispatcher.InvokeAsync(() => OnTyping(t));
            connection.ErrorReceived += text => dispatcher.InvokeAsync(() => StatusText = "Ошибка сервера: " + text);
            connection.Disconnected += ex => dispatcher.InvokeAsync(() => OnDisconnected());
        }

        public string Title
        {
            get { return "Мессенджер — " + me.UserName; }
        }

        public ConversationItem? Selected
        {
            get { return selected; }
            set
            {
                if (SetField(ref selected, value))
                {
                    TypingText = "";

                    if (value != null)
                    {
                        value.Unread = 0;
                        _ = LoadSelectedAsync(value);
                    }
                }
            }
        }

        public string InputText
        {
            get { return inputText; }
            set
            {
                if (SetField(ref inputText, value))
                {
                    NotifyTyping();
                }
            }
        }

        public string StatusText
        {
            get { return statusText; }
            set { SetField(ref statusText, value); }
        }

        public string TypingText
        {
            get { return typingText; }
            set { SetField(ref typingText, value); }
        }

        public bool IsConnected
        {
            get { return isConnected; }
            set { SetField(ref isConnected, value); }
        }

        public async Task StartAsync()
        {
            Selected = general;
            heartbeat.Start(session.Host, Defaults.UdpPort, session.Token);
            await ConnectLoopAsync();
        }

        public async Task ShutdownAsync()
        {
            closing = true;
            typingTimer.Stop();
            connection.Close();

            try
            {
                await heartbeat.StopAsync();
            }
            catch (Exception)
            {
            }

            try
            {
                await api.LogoutAsync();
            }
            catch (Exception)
            {
            }
        }

        private async Task ConnectLoopAsync()
        {
            if (connecting)
            {
                return;
            }

            connecting = true;

            try
            {
                while (closing == false && sessionExpired == false)
                {
                    try
                    {
                        SetConnected(false, "Подключение к серверу...");
                        await connection.ConnectAsync(session.Host, session.TcpPort, session.Token);
                        await ReloadAsync();

                        if (connection.IsConnected)
                        {
                            SetConnected(true, "Связь с сервером есть");
                            return;
                        }
                    }
                    catch (ApiError ex)
                    {
                        if (ex.StatusCode == 401)
                        {
                            sessionExpired = true;
                            SetConnected(false, "Сессия недействительна. Закройте окно и войдите заново.");
                            return;
                        }

                        SetConnected(false, ex.Message + ". Повтор через 3 секунды...");
                    }

                    await Task.Delay(TimeSpan.FromSeconds(3));
                }
            }
            finally
            {
                connecting = false;
            }
        }

        private void OnDisconnected()
        {
            if (closing)
            {
                return;
            }

            SetConnected(false, "Соединение потеряно...");
            _ = ConnectLoopAsync();
        }

        private void SetConnected(bool value, string text)
        {
            IsConnected = value;
            StatusText = text;
            CommandManager.InvalidateRequerySuggested();
        }

        private async Task ReloadAsync()
        {
            await RefreshUsersAsync();

            foreach (ConversationItem conversation in Conversations)
            {
                if (conversation != selected)
                {
                    conversation.HistoryLoaded = false;
                }
            }

            ConversationItem current = selected ?? general;
            await LoadHistoryAsync(current);
        }

        private async Task RefreshUsersAsync()
        {
            List<UserDto> users = await api.GetUsersAsync();

            foreach (UserDto user in users)
            {
                if (user.Id == me.Id)
                {
                    continue;
                }

                ConversationItem? conversation = FindConversation(user.Id);

                if (conversation == null)
                {
                    conversation = new ConversationItem(user.Id, user.UserName);
                    Conversations.Add(conversation);
                }

                conversation.Title = user.UserName;
                conversation.IsOnline = user.IsOnline;
            }
        }

        private async Task RefreshUsersSafeAsync()
        {
            try
            {
                await RefreshUsersAsync();
            }
            catch (ApiError ex)
            {
                StatusText = ex.Message;
            }
        }

        private async Task LoadSelectedAsync(ConversationItem conversation)
        {
            try
            {
                if (conversation.HistoryLoaded)
                {
                    ScrollToEndRequested?.Invoke();
                    return;
                }

                await LoadHistoryAsync(conversation);
            }
            catch (ApiError ex)
            {
                StatusText = ex.Message;
            }
        }

        private async Task LoadHistoryAsync(ConversationItem conversation)
        {
            List<MessageDto> history = await api.GetHistoryAsync(conversation.UserId, null, 50);

            int maxId = 0;
            if (history.Count > 0)
            {
                maxId = history[history.Count - 1].Id;
            }

            List<MessageItem> live = conversation.Messages.Where(x => x.Id > maxId).ToList();

            conversation.Messages.Clear();
            foreach (MessageDto message in history)
            {
                conversation.Messages.Add(ToItem(message));
            }

            foreach (MessageItem item in live)
            {
                conversation.Messages.Add(item);
            }

            conversation.HistoryLoaded = true;
            conversation.CanLoadOlder = history.Count >= 50;

            if (conversation == selected)
            {
                ScrollToEndRequested?.Invoke();
            }
        }

        private async Task LoadOlderAsync()
        {
            ConversationItem? conversation = selected;

            if (conversation == null || conversation.Messages.Count == 0)
            {
                return;
            }

            try
            {
                int beforeId = conversation.Messages[0].Id;
                List<MessageDto> older = await api.GetHistoryAsync(conversation.UserId, beforeId, 50);

                for (int i = older.Count - 1; i >= 0; i--)
                {
                    conversation.Messages.Insert(0, ToItem(older[i]));
                }

                conversation.CanLoadOlder = older.Count >= 50;
            }
            catch (ApiError ex)
            {
                StatusText = ex.Message;
            }
        }

        private bool CanSend()
        {
            return isConnected && selected != null && inputText.Trim() != "";
        }

        private async Task SendAsync()
        {
            ConversationItem? conversation = selected;
            string text = inputText.Trim();

            if (conversation == null || text == "")
            {
                return;
            }

            try
            {
                await connection.SendMessageAsync(conversation.UserId, text);
                InputText = "";
            }
            catch (ApiError ex)
            {
                StatusText = ex.Message;
            }
        }

        private void OnMessage(MessageDto message)
        {
            ConversationItem? conversation;

            if (message.RecipientId == null)
            {
                conversation = general;
            }
            else
            {
                int otherId = message.SenderId == me.Id ? message.RecipientId.Value : message.SenderId;
                conversation = FindConversation(otherId);

                if (conversation == null)
                {
                    string name = message.SenderId == me.Id ? "Пользователь " + otherId : message.SenderName;
                    conversation = new ConversationItem(otherId, name);
                    Conversations.Add(conversation);
                    _ = RefreshUsersSafeAsync();
                }
            }

            if (conversation.Messages.Any(x => x.Id == message.Id))
            {
                return;
            }

            conversation.Messages.Add(ToItem(message));

            if (conversation == selected)
            {
                ScrollToEndRequested?.Invoke();
            }
            else if (message.SenderId != me.Id)
            {
                conversation.Unread++;
            }

            if (message.SenderId != me.Id)
            {
                Action? handler = IncomingMessage;
                if (handler != null)
                {
                    handler();
                }
            }
        }

        private void OnPresence(PresenceDto presence)
        {
            if (presence.UserId == me.Id)
            {
                return;
            }

            ConversationItem? conversation = FindConversation(presence.UserId);

            if (conversation == null)
            {
                _ = RefreshUsersSafeAsync();
                return;
            }

            conversation.IsOnline = presence.IsOnline;
        }

        private void OnTyping(TypingDto typing)
        {
            if (typing.UserId == me.Id || selected == null)
            {
                return;
            }

            bool relevant = (typing.RecipientId == null && selected.UserId == null)
                || (typing.RecipientId != null && selected.UserId == typing.UserId);

            if (relevant)
            {
                TypingText = typing.UserName + " печатает...";
                typingTimer.Stop();
                typingTimer.Start();
            }
        }

        private void OnTypingTimerTick(object? sender, EventArgs e)
        {
            typingTimer.Stop();
            TypingText = "";
        }

        private void NotifyTyping()
        {
            if (isConnected == false || selected == null || inputText == "")
            {
                return;
            }

            if (DateTime.UtcNow - lastTypingSent < TimeSpan.FromSeconds(3))
            {
                return;
            }

            lastTypingSent = DateTime.UtcNow;
            _ = connection.SendTypingAsync(selected.UserId);
        }

        private ConversationItem? FindConversation(int userId)
        {
            foreach (ConversationItem conversation in Conversations)
            {
                if (conversation.UserId == userId)
                {
                    return conversation;
                }
            }

            return null;
        }

        private MessageItem ToItem(MessageDto message)
        {
            DateTime local = message.SentAt.ToLocalTime();

            MessageItem item = new MessageItem();
            item.Id = message.Id;
            item.SenderId = message.SenderId;
            item.SenderName = message.SenderName;
            item.Text = message.Text;
            item.TimeText = local.Date == DateTime.Today ? local.ToString("HH:mm") : local.ToString("dd.MM HH:mm");
            item.IsMine = message.SenderId == me.Id;
            return item;
        }
    }
}
