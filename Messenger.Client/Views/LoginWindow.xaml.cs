using System.Windows;
using Messenger.Client.ViewModels;

namespace Messenger.Client.Views
{
    public partial class LoginWindow : Window
    {
        private LoginViewModel viewModel = new LoginViewModel();

        public LoginWindow()
        {
            InitializeComponent();
            DataContext = viewModel;
            viewModel.LoggedIn += OnLoggedIn;
        }

        private void OnPasswordChanged(object sender, RoutedEventArgs e)
        {
            viewModel.Password = PasswordInput.Password;
        }

        private void OnLoggedIn(ChatSession session)
        {
            ChatWindow chat = new ChatWindow(session);
            Application.Current.MainWindow = chat;
            chat.Show();
            Close();
        }
    }
}
