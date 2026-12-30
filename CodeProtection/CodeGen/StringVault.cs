using System.Collections.Generic;

namespace CodeProtection
{
    // Turns a protected string back into its real text while the game runs.
    // It remembers strings it has already decoded so asking again is instant.
    public static class StringVault
    {
        static readonly Dictionary<string, string> _cache = new Dictionary<string, string>();

        public static string Get(string cipher)
        {
            if (string.IsNullOrEmpty(cipher)) return cipher;
            lock (_cache)
            {
                string hit;
                if (_cache.TryGetValue(cipher, out hit)) return hit;
            }
            string plain;
            try
            {
                byte[] data = System.Convert.FromBase64String(cipher);
                byte[] dec = CpAes.DecryptCtr(data, CpStringKey.Value);
                plain = System.Text.Encoding.UTF8.GetString(dec);
            }
            catch
            {
                plain = cipher;
            }
            lock (_cache)
            {
                _cache[cipher] = plain;
            }
            return plain;
        }
    }
}
