using System.Collections.ObjectModel;
using Messenger.Client.Mvvm;

namespace Messenger.Client.ViewModels
{
    public class MessageItem
    {
        public int Id { get; set; }
        public int SenderId { get; set; }
        public string SenderName { get; set; } = "";
        public string Text { get; set; } = "";
        public string TimeText { get; set; } = "";
        public bool IsMine { get; set; }
    }

    public class ConversationItem : ObservableObject
    {
        private string title;
        private bool isOnline = false;
        private int unread = 0;
        private bool canLoadOlder = false;

        public int? UserId { get; }
        public bool HistoryLoaded { get; set; } = false;
        public ObservableCollection<MessageItem> Messages { get; } = new ObservableCollection<MessageItem>();

        public ConversationItem(int? userId, string title)
        {
            UserId = userId;
            this.title = title;
        }

        public bool IsGeneral
        {
            get { return UserId == null; }
        }

        public bool IsUser
        {
            get { return UserId != null; }
        }

        public string Title
        {
            get { return title; }
            set { SetField(ref title, value); }
        }

        public bool IsOnline
        {
            get { return isOnline; }
            set { SetField(ref isOnline, value); }
        }

        public int Unread
        {
            get { return unread; }
            set
            {
                if (SetField(ref unread, value))
                {
                    OnPropertyChanged(nameof(HasUnread));
                }
            }
        }

        public bool HasUnread
        {
            get { return unread > 0; }
        }

        public bool CanLoadOlder
        {
            get { return canLoadOlder; }
            set { SetField(ref canLoadOlder, value); }
        }
    }
}
