using System.IO;
using System.Text.Json;

namespace Messenger.Client.ViewModels
{
    public class AppSettings
    {
        public string LastHost { get; set; } = "localhost";
        public string LastUserName { get; set; } = "";

        private static string FilePath
        {
            get
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MessengerClient");
                return Path.Combine(folder, "settings.json");
            }
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                    if (settings != null)
                    {
                        return settings;
                    }
                }
            }
            catch (Exception)
            {
            }

            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
            }
            catch (Exception)
            {
            }
        }
    }
}
