using System.Text.Json;

namespace Messenger.Shared
{
    public class Packet
    {
        public string Type { get; set; } = "";
        public JsonElement? Data { get; set; }

        public static Packet Create(string type, object? data = null)
        {
            Packet packet = new Packet();
            packet.Type = type;

            if (data != null)
            {
                packet.Data = JsonSerializer.SerializeToElement(data, data.GetType(), JsonSettings.Options);
            }

            return packet;
        }

        public T GetData<T>()
        {
            if (Data == null)
            {
                throw new InvalidDataException("В пакете нет поля data");
            }

            T? result = Data.Value.Deserialize<T>(JsonSettings.Options);

            if (result == null)
            {
                throw new InvalidDataException("Неверное поле data");
            }

            return result;
        }

        public string ToJson()
        {
            return JsonSerializer.Serialize(this, JsonSettings.Options);
        }

        public static Packet Parse(string json)
        {
            Packet? packet = JsonSerializer.Deserialize<Packet>(json, JsonSettings.Options);

            if (packet == null || packet.Type == "")
            {
                throw new InvalidDataException("В пакете нет поля type");
            }

            return packet;
        }
    }
}
