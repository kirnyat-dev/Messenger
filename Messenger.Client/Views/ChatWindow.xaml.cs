using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using Messenger.Client.ViewModels;

namespace Messenger.Client.Views
{
    public partial class ChatWindow : Window
    {
        private ChatViewModel viewModel;
        private bool closingStarted = false;
        private bool done = false;

        public ChatWindow(ChatSession session)
        {
            InitializeComponent();

            viewModel = new ChatViewModel(session);
            DataContext = viewModel;

            viewModel.ScrollToEndRequested += ScrollToEnd;
            viewModel.IncomingMessage += OnIncomingMessage;

            Loaded += OnWindowLoaded;
        }

        private async void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            await viewModel.StartAsync();
            InputBox.Focus();
        }

        private void ScrollToEnd()
        {
            Dispatcher.InvokeAsync(() =>
            {
                int count = MessagesList.Items.Count;
                if (count > 0)
                {
                    MessagesList.ScrollIntoView(MessagesList.Items[count - 1]);
                }
            }, DispatcherPriority.Background);
        }

        private void OnIncomingMessage()
        {
            if (IsActive == false)
            {
                System.Media.SystemSounds.Asterisk.Play();
            }
        }

        protected override async void OnClosing(CancelEventArgs e)
        {
            if (done)
            {
                base.OnClosing(e);
                return;
            }

            e.Cancel = true;

            if (closingStarted)
            {
                return;
            }

            closingStarted = true;
            await viewModel.ShutdownAsync();
            done = true;
            Close();
        }
    }
}
