using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace LumiNote
{
    public static class CryptoVault
    {
        private const int DefaultIterations = 50000;
        private const int SaltBytes = 16;
        private const int KeyBytes = 32; // AES-256
        private const int IvBytes = 16;

        public static VaultConfig CreateConfig(string password)
        {
            byte[] salt = new byte[SaltBytes];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(salt);
            }
            byte[] verifier = DeriveVerifier(password, salt, DefaultIterations);
            VaultConfig cfg = new VaultConfig();
            cfg.IsConfigured = true;
            cfg.SaltBase64 = Convert.ToBase64String(salt);
            cfg.HashBase64 = Convert.ToBase64String(verifier);
            cfg.Iterations = DefaultIterations;
            return cfg;
        }

        public static bool VerifyPassword(VaultConfig cfg, string password)
        {
            if (cfg == null || !cfg.IsConfigured || string.IsNullOrEmpty(password)) return false;
            try
            {
                byte[] salt = Convert.FromBase64String(cfg.SaltBase64);
                byte[] expected = Convert.FromBase64String(cfg.HashBase64);
                int iter = cfg.Iterations > 1000 ? cfg.Iterations : DefaultIterations;
                byte[] actual = DeriveVerifier(password, salt, iter);
                return FixedTimeEquals(expected, actual);
            }
            catch
            {
                return false;
            }
        }

        public static byte[] DeriveSessionKey(VaultConfig cfg, string password)
        {
            byte[] salt = Convert.FromBase64String(cfg.SaltBase64);
            int iter = cfg.Iterations > 1000 ? cfg.Iterations : DefaultIterations;
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(password, salt, iter))
            {
                return kdf.GetBytes(KeyBytes);
            }
        }

        private static byte[] DeriveVerifier(string password, byte[] salt, int iterations)
        {
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(password, salt, iterations))
            {
                byte[] key = kdf.GetBytes(KeyBytes);
                using (SHA256 sha = SHA256.Create())
                {
                    return sha.ComputeHash(key);
                }
            }
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        public static string EncryptString(string plainText, byte[] key)
        {
            if (plainText == null) plainText = "";
            byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
            byte[] encrypted = EncryptBytes(plainBytes, key);
            return Convert.ToBase64String(encrypted);
        }

        public static string DecryptString(string base64Cipher, byte[] key)
        {
            if (string.IsNullOrEmpty(base64Cipher)) return "";
            byte[] cipherBytes = Convert.FromBase64String(base64Cipher);
            byte[] plainBytes = DecryptBytes(cipherBytes, key);
            return Encoding.UTF8.GetString(plainBytes);
        }

        public static byte[] EncryptBytes(byte[] plainBytes, byte[] key)
        {
            byte[] iv = new byte[IvBytes];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(iv);
            }

            byte[] cipher;
            using (Aes aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = key;
                aes.IV = iv;
                using (MemoryStream ms = new MemoryStream())
                {
                    using (CryptoStream cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
                    {
                        cs.Write(plainBytes, 0, plainBytes.Length);
                        cs.FlushFinalBlock();
                    }
                    cipher = ms.ToArray();
                }
            }

            // Format: [16-byte IV][cipher][32-byte HMAC-SHA256]
            byte[] macKey = DeriveMacKey(key);
            byte[] ivAndCipher = new byte[iv.Length + cipher.Length];
            Buffer.BlockCopy(iv, 0, ivAndCipher, 0, iv.Length);
            Buffer.BlockCopy(cipher, 0, ivAndCipher, iv.Length, cipher.Length);

            byte[] mac;
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
            {
                mac = hmac.ComputeHash(ivAndCipher);
            }

            byte[] output = new byte[ivAndCipher.Length + mac.Length];
            Buffer.BlockCopy(ivAndCipher, 0, output, 0, ivAndCipher.Length);
            Buffer.BlockCopy(mac, 0, output, ivAndCipher.Length, mac.Length);
            return output;
        }

        public static byte[] DecryptBytes(byte[] blob, byte[] key)
        {
            if (blob == null || blob.Length < IvBytes + 32 + 16)
                throw new CryptographicException("Invalid encrypted payload.");

            int ivAndCipherLen = blob.Length - 32;
            byte[] ivAndCipher = new byte[ivAndCipherLen];
            byte[] mac = new byte[32];
            Buffer.BlockCopy(blob, 0, ivAndCipher, 0, ivAndCipherLen);
            Buffer.BlockCopy(blob, ivAndCipherLen, mac, 0, 32);

            byte[] macKey = DeriveMacKey(key);
            byte[] expectedMac;
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
            {
                expectedMac = hmac.ComputeHash(ivAndCipher);
            }
            if (!FixedTimeEquals(mac, expectedMac))
                throw new CryptographicException("Encrypted data integrity check failed.");

            byte[] iv = new byte[IvBytes];
            Buffer.BlockCopy(ivAndCipher, 0, iv, 0, IvBytes);

            using (Aes aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = key;
                aes.IV = iv;
                using (MemoryStream ms = new MemoryStream())
                {
                    using (CryptoStream cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Write))
                    {
                        cs.Write(ivAndCipher, IvBytes, ivAndCipherLen - IvBytes);
                        cs.FlushFinalBlock();
                    }
                    return ms.ToArray();
                }
            }
        }

        private static byte[] DeriveMacKey(byte[] encKey)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] prefix = Encoding.UTF8.GetBytes("LumiNote-MAC-v1:");
                byte[] buf = new byte[prefix.Length + encKey.Length];
                Buffer.BlockCopy(prefix, 0, buf, 0, prefix.Length);
                Buffer.BlockCopy(encKey, 0, buf, prefix.Length, encKey.Length);
                return sha.ComputeHash(buf);
            }
        }

        public static string ComputeSha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(data);
                StringBuilder sb = new StringBuilder(h.Length * 2);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static string ComputeFileSha256Hex(string filePath)
        {
            using (FileStream fs = File.OpenRead(filePath))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(h.Length * 2);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
