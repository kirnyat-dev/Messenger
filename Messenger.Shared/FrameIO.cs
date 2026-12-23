using System.Buffers.Binary;
using System.Text;

namespace Messenger.Shared
{
    public static class FrameIO
    {
        public const int MaxFrameSize = 64 * 1024;

        public static async Task WriteFrameAsync(Stream stream, string text, CancellationToken token = default)
        {
            byte[] body = Encoding.UTF8.GetBytes(text);

            if (body.Length > MaxFrameSize)
            {
                throw new InvalidDataException("Сообщение слишком большое");
            }

            byte[] frame = new byte[4 + body.Length];
            BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
            body.CopyTo(frame, 4);

            await stream.WriteAsync(frame, 0, frame.Length, token);
            await stream.FlushAsync(token);
        }

        public static async Task<string?> ReadFrameAsync(Stream stream, CancellationToken token = default)
        {
            byte[] header = new byte[4];

            bool gotHeader = await ReadExactlyAsync(stream, header, true, token);
            if (gotHeader == false)
            {
                return null;
            }

            int length = BinaryPrimitives.ReadInt32BigEndian(header);

            if (length < 0 || length > MaxFrameSize)
            {
                throw new InvalidDataException("Неверная длина кадра: " + length);
            }

            byte[] body = new byte[length];
            await ReadExactlyAsync(stream, body, false, token);

            return Encoding.UTF8.GetString(body);
        }

        private static async Task<bool> ReadExactlyAsync(Stream stream, byte[] buffer, bool allowCloseAtStart, CancellationToken token)
        {
            int offset = 0;

            while (offset < buffer.Length)
            {
                int n = await stream.ReadAsync(buffer, offset, buffer.Length - offset, token);

                if (n == 0)
                {
                    if (offset == 0 && allowCloseAtStart)
                    {
                        return false;
                    }

                    throw new EndOfStreamException("Соединение оборвалось посреди кадра");
                }

                offset = offset + n;
            }

            return true;
        }
    }
}
