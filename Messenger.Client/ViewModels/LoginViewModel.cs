using System.Collections.ObjectModel;
using System.Windows.Input;
using Messenger.Client.Mvvm;
using Messenger.ClientCore;
using Messenger.Shared;

namespace Messenger.Client.ViewModels
{
    public class LoginViewModel : ObservableObject
    {
        private ApiClient api = new ApiClient();
        private AppSettings settings = AppSettings.Load();

        private string host = "";
        private string userName = "";
        private string password = "";
        private string status = "";
        private bool isBusy = false;
        private FoundServer? selectedServer;

        public ObservableCollection<FoundServer> Servers { get; } = new ObservableCollection<FoundServer>();

        public ICommand LoginCommand { get; }
        public ICommand RegisterCommand { get; }
        public ICommand FindServersCommand { get; }

        public event Action<ChatSession>? LoggedIn;

        public LoginViewModel()
        {
            host = settings.LastHost;
            userName = settings.LastUserName;

            LoginCommand = new AsyncRelayCommand(() => EnterAsync(false));
            RegisterCommand = new AsyncRelayCommand(() => EnterAsync(true));
            FindServersCommand = new AsyncRelayCommand(FindServersAsync);
        }

        public string Host
        {
            get { return host; }
            set { SetField(ref host, value); }
        }

        public string UserName
        {
            get { return userName; }
            set { SetField(ref userName, value); }
        }

        public string Password
        {
            get { return password; }
            set { SetField(ref password, value); }
        }

        public string Status
        {
            get { return status; }
            set { SetField(ref status, value); }
        }

        public bool IsBusy
        {
            get { return isBusy; }
            set { SetField(ref isBusy, value); }
        }

        public FoundServer? SelectedServer
        {
            get { return selectedServer; }
            set
            {
                if (SetField(ref selectedServer, value) && value != null)
                {
                    Host = value.Address;
                }
            }
        }

        private async Task FindServersAsync()
        {
            IsBusy = true;
            Status = "Ищу серверы...";

            try
            {
                List<FoundServer> found = await ServerDiscovery.DiscoverAsync(TimeSpan.FromSeconds(2));

                Servers.Clear();
                foreach (FoundServer server in found)
                {
                    Servers.Add(server);
                }

                if (found.Count == 0)
                {
                    Status = "Серверы не найдены. Введите адрес вручную.";
                }
                else
                {
                    Status = "Найдено серверов: " + found.Count;
                }
            }
            catch (Exception ex)
            {
                Status = "Ошибка поиска: " + ex.Message;
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task EnterAsync(bool register)
        {
            string hostName = Host.Trim();
            string name = UserName.Trim();

            if (hostName == "" || name == "" || Password == "")
            {
                Status = "Заполните адрес сервера, логин и пароль";
                return;
            }

            int httpPort = Defaults.HttpPort;
            int tcpPort = Defaults.TcpPort;

            if (SelectedServer != null && SelectedServer.Address == hostName)
            {
                httpPort = SelectedServer.HttpPort;
                tcpPort = SelectedServer.TcpPort;
            }

            IsBusy = true;
            Status = register ? "Регистрация..." : "Вход...";

            try
            {
                api.SetServer(hostName, httpPort);

                if (register)
                {
                    await api.RegisterAsync(name, Password);
                }

                LoginResponse response = await api.LoginAsync(name, Password);

                settings.LastHost = hostName;
                settings.LastUserName = name;
                settings.Save();

                Status = "";
                ChatSession session = new ChatSession(api, response.User, response.Token, hostName, httpPort, tcpPort);

                Action<ChatSession>? handler = LoggedIn;
                if (handler != null)
                {
                    handler(session);
                }
            }
            catch (ApiError ex)
            {
                Status = ex.Message;
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
