namespace LeanMemory
{
    /// <summary>Reads the size of a PNG or JPEG image from its first bytes, without unpacking it.</summary>
    public static class ImageHeader
    {
        public static bool TryReadSize(byte[] data, out int width, out int height)
        {
            width = height = 0;
            if (data == null || data.Length < 24) return false;
            if (data[0] == 0x89 && data[1] == 'P' && data[2] == 'N' && data[3] == 'G')
            {
                width = data[16] << 24 | data[17] << 16 | data[18] << 8 | data[19];
                height = data[20] << 24 | data[21] << 16 | data[22] << 8 | data[23];
                return width > 0 && height > 0;
            }
            return data[0] == 0xFF && data[1] == 0xD8 && TryReadJpeg(data, out width, out height);
        }

        // A JPEG is a row of sections, each with its length; the one that starts the picture holds its size.
        private static bool TryReadJpeg(byte[] data, out int width, out int height)
        {
            width = height = 0;
            int at = 2;
            while (at + 9 < data.Length)
            {
                if (data[at] != 0xFF) return false;
                byte kind = data[at + 1];
                if (kind == 0xFF) { at++; continue; }
                bool startsPicture = kind >= 0xC0 && kind <= 0xCF && kind != 0xC4 && kind != 0xC8 && kind != 0xCC;
                if (startsPicture)
                {
                    height = data[at + 5] << 8 | data[at + 6];
                    width = data[at + 7] << 8 | data[at + 8];
                    return width > 0 && height > 0;
                }
                at += 2 + (data[at + 2] << 8 | data[at + 3]);
            }
            return false;
        }
    }
}
