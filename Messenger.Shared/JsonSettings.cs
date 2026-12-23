using System.Text.Json;

namespace Messenger.Shared
{
    public static class JsonSettings
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
    }
}
