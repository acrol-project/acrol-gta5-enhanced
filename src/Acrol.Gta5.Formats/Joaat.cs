namespace Acrol.Gta5.Formats
{
    /// <summary>
    /// Jenkins one-at-a-time hash, as the game uses it to turn names into 32-bit identifiers:
    /// ASCII letters are lower-cased and backslashes become forward slashes before hashing.
    /// </summary>
    public static class Joaat
    {
        public static uint Hash(string text)
        {
            if (text == null) throw new System.ArgumentNullException(nameof(text));

            uint h = 0;
            foreach (char raw in text)
            {
                char c = raw;
                if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
                else if (c == '\\') c = '/';

                h += (byte)c;
                h += h << 10;
                h ^= h >> 6;
            }
            h += h << 3;
            h ^= h >> 11;
            h += h << 15;
            return h;
        }
    }
}
