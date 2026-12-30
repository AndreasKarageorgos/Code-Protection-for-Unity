#if UNITY_EDITOR
using System;
using System.Security.Cryptography;

namespace CodeProtection.Editor
{
    public static class CodeProtectionAes
    {
        public static byte[] NewKey()
        {
            var k = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(k);
            return k;
        }

        public static byte[] EncryptCtr(byte[] plain, byte[] key)
        {
            byte[] iv = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(iv);
            byte[] outBuf = new byte[16 + plain.Length];
            Buffer.BlockCopy(iv, 0, outBuf, 0, 16);
            CtrXor(plain, 0, outBuf, 16, plain.Length, key, iv);
            return outBuf;
        }

        // CTR is symmetric; provided for a self test of the scheme.
        public static byte[] DecryptCtr(byte[] fileBytes, byte[] key)
        {
            if (fileBytes.Length <= 16) return new byte[0];
            byte[] iv = new byte[16];
            Buffer.BlockCopy(fileBytes, 0, iv, 0, 16);
            int len = fileBytes.Length - 16;
            byte[] outBuf = new byte[len];
            CtrXor(fileBytes, 16, outBuf, 0, len, key, iv);
            return outBuf;
        }

        static void CtrXor(byte[] src, int srcOff, byte[] dst, int dstOff, int len, byte[] key, byte[] iv)
        {
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Key = key;
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.None;
                using (var enc = aes.CreateEncryptor())
                {
                    byte[] counter = (byte[])iv.Clone();
                    byte[] stream = new byte[16];
                    int bi = 16;
                    for (int i = 0; i < len; i++, bi++)
                    {
                        if (bi == 16)
                        {
                            enc.TransformBlock(counter, 0, 16, stream, 0);
                            for (int b = 15; b >= 0; b--) { if (counter[b] == 255) { counter[b] = 0; continue; } counter[b] += 1; break; }
                            bi = 0;
                        }
                        dst[dstOff + i] = (byte)(src[srcOff + i] ^ stream[bi]);
                    }
                }
            }
        }
    }
}
#endif
