using System.Security.Cryptography;
using System.Text;

namespace JobApplyBot.Helpers;

/// <summary>
/// AES-256-CBC encryption for storing SMTP passwords at rest.
/// The key is derived from the app's JWT secret so it is never
/// stored separately — if the JWT key changes, re-enter passwords.
/// </summary>
public static class EncryptionHelper
{
    // Derive a 32-byte AES key from the application secret
    private static byte[] DeriveKey(string appSecret)
    {
        using var sha = SHA256.Create();
        return sha.ComputeHash(Encoding.UTF8.GetBytes(appSecret));
    }

    /// <summary>Encrypt plain text. Returns Base64(IV + CipherText).</summary>
    public static string Encrypt(string plainText, string appSecret)
    {
        var key = DeriveKey(appSecret);
        using var aes = Aes.Create();
        aes.Key  = key;
        aes.Mode = CipherMode.CBC;
        aes.GenerateIV();

        using var encryptor = aes.CreateEncryptor();
        var plain  = Encoding.UTF8.GetBytes(plainText);
        var cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);

        // Prepend IV so we can decrypt later (IV is not secret)
        var result = new byte[aes.IV.Length + cipher.Length];
        Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);
        Buffer.BlockCopy(cipher, 0, result, aes.IV.Length, cipher.Length);

        return Convert.ToBase64String(result);
    }

    /// <summary>Decrypt a value produced by <see cref="Encrypt"/>.</summary>
    public static string Decrypt(string encryptedBase64, string appSecret)
    {
        var key  = DeriveKey(appSecret);
        var data = Convert.FromBase64String(encryptedBase64);

        using var aes = Aes.Create();
        aes.Key  = key;
        aes.Mode = CipherMode.CBC;

        // First 16 bytes are the IV
        var iv     = new byte[16];
        var cipher = new byte[data.Length - 16];
        Buffer.BlockCopy(data, 0,  iv,     0, 16);
        Buffer.BlockCopy(data, 16, cipher, 0, cipher.Length);

        aes.IV = iv;
        using var decryptor = aes.CreateDecryptor();
        var plain = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
        return Encoding.UTF8.GetString(plain);
    }
}
