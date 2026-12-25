using System;
using System.Collections.Generic;
using System.Text;

namespace Cinderella.Core.Services
{
    public static class HeSdkKvParser
    {
        public static Dictionary<string, byte[]> Parse(byte[] kv, byte[] crc)
        {
            var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            if (kv == null || crc == null || kv.Length < 8 || crc.Length < 8)
                return result;

            var version = BitConverter.ToUInt32(crc, 4);
            uint size;
            if (version >= 4 && crc.Length >= 36)
            {
                var size28 = BitConverter.ToUInt32(crc, 28);
                var size32 = BitConverter.ToUInt32(crc, 32);
                size = size28 > 0 && 4L + size28 <= kv.Length ? size28 : size32;
            }
            else
            {
                size = BitConverter.ToUInt32(kv, 0);
            }

            if (size == 0) size = (uint)(kv.Length - 4);
            var end = (int)Math.Min(kv.Length, 4L + size);
            var pos = 4;
            (_, pos) = ReadVarint(kv, pos, end);

            while (pos < end)
            {
                var (keyLen, nextPos) = ReadVarint(kv, pos, end);
                pos = nextPos;
                if (keyLen <= 0 || keyLen > 300 || pos + keyLen > end) break;
                var key = Encoding.UTF8.GetString(kv, pos, keyLen);
                pos += keyLen;

                var (valLen, valPos) = ReadVarint(kv, pos, end);
                pos = valPos;
                if (valLen < 0 || pos + valLen > end) break;

                var val = new byte[valLen];
                if (valLen > 0) Buffer.BlockCopy(kv, pos, val, 0, valLen);
                result[key] = val; // Later entry overwrites earlier append-only MMKV entry.
                pos += valLen;
            }

            return result;
        }

        public static string DecodeString(byte[] value)
        {
            if (value == null || value.Length == 0) return "";
            var (len, pos) = ReadVarint(value, 0, value.Length);
            if (len <= 0 || pos + len > value.Length) return "";
            return Encoding.UTF8.GetString(value, pos, len);
        }

        public static (int Value, int NextPosition) ReadVarint(byte[] data, int start, int limit)
        {
            var pos = start;
            long result = 0;
            var shift = 0;
            while (pos < limit)
            {
                var b = data[pos++];
                result |= (long)(b & 0x7F) << shift;
                shift += 7;
                if (b < 0x80) return ((int)Math.Clamp(result, 0, int.MaxValue), pos);
                if (shift > 35) break;
            }
            return (0, pos);
        }
    }
}
