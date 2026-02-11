using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using Microsoft.SemanticKernel;

namespace AIDs.Shared.Testing.Plugins;

/// <summary>
/// 加密工具插件 - 提供 AES 加密/解密和 HMACSHA256 签名等功能
/// 用于测试脚本或任何需要加密的场景
/// </summary>
public sealed class CryptoPlugin
{
    private const int SaltSize = 16;
    private const int IvSize = 16;
    private const int KeySize = 32; // AES-256
    private const int Pbkdf2Iterations = 100000;

    #region PBKDF2 加密/解密（推荐）

    /// <summary>
    /// 使用 PBKDF2 密钥派生 + AES-256-CBC 加密
    /// </summary>
    [KernelFunction, Description("使用 AES-256-CBC 模式加密文本，使用 PBKDF2-HMAC-SHA256 从密码派生密钥。输出格式：Base64(Salt[16] + IV[16] + CipherText)")]
    public string AesEncryptWithPassword(
        [Description("要加密的明文")] string plainText,
        [Description("加密密码，将通过 PBKDF2 派生为 AES-256 密钥")] string password)
    {
        // 生成随机 Salt 和 IV
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var iv = RandomNumberGenerator.GetBytes(IvSize);
        
        // 使用 PBKDF2 从密码派生 AES-256 密钥
        var key = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Pbkdf2Iterations,
            HashAlgorithmName.SHA256,
            KeySize);

        // AES-256-CBC 加密
        using var aes = Aes.Create();
        aes.Key = key;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var encryptor = aes.CreateEncryptor();
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

        // 拼接 Salt + IV + CipherText
        var combined = new byte[salt.Length + iv.Length + cipherBytes.Length];
        Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
        Buffer.BlockCopy(iv, 0, combined, salt.Length, iv.Length);
        Buffer.BlockCopy(cipherBytes, 0, combined, salt.Length + iv.Length, cipherBytes.Length);

        return Convert.ToBase64String(combined);
    }

    /// <summary>
    /// 使用 PBKDF2 密钥派生 + AES-256-CBC 解密
    /// </summary>
    [KernelFunction, Description("使用 AES-256-CBC 模式解密密文，使用 PBKDF2-HMAC-SHA256 从密码派生密钥。输入格式：Base64(Salt[16] + IV[16] + CipherText)")]
    public string AesDecryptWithPassword(
        [Description("Base64 编码的密文，格式为 Salt(16) + IV(16) + CipherText")] string cipherText,
        [Description("解密密码，将通过 PBKDF2 派生为 AES-256 密钥")] string password)
    {
        // 解码 Base64
        var allBytes = Convert.FromBase64String(cipherText);
        
        // 验证最小长度
        if (allBytes.Length < SaltSize + IvSize + 16)
            throw new ArgumentException("密文格式不正确，长度不足");

        // 提取 Salt、IV 和密文
        var salt = allBytes[..SaltSize];
        var iv = allBytes[SaltSize..(SaltSize + IvSize)];
        var actualCipher = allBytes[(SaltSize + IvSize)..];

        // 使用 PBKDF2 从密码派生 AES-256 密钥
        var key = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Pbkdf2Iterations,
            HashAlgorithmName.SHA256,
            KeySize);

        // AES-256-CBC 解密
        using var aes = Aes.Create();
        aes.Key = key;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var decryptor = aes.CreateDecryptor();
        var plainBytes = decryptor.TransformFinalBlock(actualCipher, 0, actualCipher.Length);
        
        return Encoding.UTF8.GetString(plainBytes);
    }

    #endregion

    #region 传统 AES 加密/解密（需要提供密钥）

    /// <summary>
    /// AES-CBC 加密（Base64 编码）
    /// </summary>
    [KernelFunction, Description("使用 AES-CBC 模式加密文本，返回 Base64 编码的密文")]
    public string AesEncrypt(
        [Description("要加密的明文")] string plainText,
        [Description("AES 密钥（16/24/32字节对应128/192/256位），支持 Base64 或 UTF-8 字符串")] string key,
        [Description("初始向量 IV（16字节），支持 Base64 或 UTF-8 字符串，留空则自动生成并附加到密文前")] string? iv = null)
    {
        var keyBytes = ParseKeyOrIv(key, 16, 32);
        byte[] ivBytes;
        bool prependIv = false;

        if (string.IsNullOrEmpty(iv))
        {
            ivBytes = RandomNumberGenerator.GetBytes(16);
            prependIv = true;
        }
        else
        {
            ivBytes = ParseKeyOrIv(iv, 16, 16);
        }

        using var aes = Aes.Create();
        aes.Key = keyBytes;
        aes.IV = ivBytes;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var encryptor = aes.CreateEncryptor();
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

        if (prependIv)
        {
            // IV + 密文，用于解密时提取
            var result = new byte[ivBytes.Length + cipherBytes.Length];
            Buffer.BlockCopy(ivBytes, 0, result, 0, ivBytes.Length);
            Buffer.BlockCopy(cipherBytes, 0, result, ivBytes.Length, cipherBytes.Length);
            return Convert.ToBase64String(result);
        }

        return Convert.ToBase64String(cipherBytes);
    }

    /// <summary>
    /// AES-CBC 解密
    /// </summary>
    [KernelFunction, Description("使用 AES-CBC 模式解密 Base64 编码的密文")]
    public string AesDecrypt(
        [Description("Base64 编码的密文")] string cipherTextBase64,
        [Description("AES 密钥（16/24/32字节）")] string key,
        [Description("初始向量 IV（16字节），留空则从密文前部提取")] string? iv = null)
    {
        var keyBytes = ParseKeyOrIv(key, 16, 32);
        var cipherBytes = Convert.FromBase64String(cipherTextBase64);
        byte[] ivBytes;
        byte[] actualCipher;

        if (string.IsNullOrEmpty(iv))
        {
            // 从密文前16字节提取 IV
            if (cipherBytes.Length < 16)
                throw new ArgumentException("密文太短，无法提取 IV");

            ivBytes = cipherBytes[..16];
            actualCipher = cipherBytes[16..];
        }
        else
        {
            ivBytes = ParseKeyOrIv(iv, 16, 16);
            actualCipher = cipherBytes;
        }

        using var aes = Aes.Create();
        aes.Key = keyBytes;
        aes.IV = ivBytes;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var decryptor = aes.CreateDecryptor();
        var plainBytes = decryptor.TransformFinalBlock(actualCipher, 0, actualCipher.Length);
        return Encoding.UTF8.GetString(plainBytes);
    }

    #endregion

    #region AES-GCM 加密/解密（推荐用于新项目）

    /// <summary>
    /// AES-GCM 加密（带认证和完整性校验）
    /// </summary>
    [KernelFunction, Description("使用 AES-GCM 模式加密文本，返回 Base64 编码的结果（格式：nonce + tag + 密文）")]
    public string AesGcmEncrypt(
        [Description("要加密的明文")] string plainText,
        [Description("AES 密钥（16/24/32字节）")] string key)
    {
        var keyBytes = ParseKeyOrIv(key, 16, 32);
        var nonce = RandomNumberGenerator.GetBytes(12); // GCM 推荐 12 字节
        var tag = new byte[16];
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = new byte[plainBytes.Length];

        using var aesGcm = new AesGcm(keyBytes, 16);
        aesGcm.Encrypt(nonce, plainBytes, cipherBytes, tag);

        // 格式：nonce(12) + tag(16) + cipher
        var result = new byte[nonce.Length + tag.Length + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, result, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, result, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipherBytes, 0, result, nonce.Length + tag.Length, cipherBytes.Length);

        return Convert.ToBase64String(result);
    }

    /// <summary>
    /// AES-GCM 解密
    /// </summary>
    [KernelFunction, Description("使用 AES-GCM 模式解密 Base64 编码的密文")]
    public string AesGcmDecrypt(
        [Description("Base64 编码的密文（格式：nonce + tag + 密文）")] string cipherTextBase64,
        [Description("AES 密钥（16/24/32字节）")] string key)
    {
        var keyBytes = ParseKeyOrIv(key, 16, 32);
        var data = Convert.FromBase64String(cipherTextBase64);

        if (data.Length < 28) // 12 + 16 最小
            throw new ArgumentException("密文格式不正确");

        var nonce = data[..12];
        var tag = data[12..28];
        var cipherBytes = data[28..];
        var plainBytes = new byte[cipherBytes.Length];

        using var aesGcm = new AesGcm(keyBytes, 16);
        aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }

    #endregion

    #region 哈希和签名

    /// <summary>
    /// HMAC-SHA256 签名
    /// </summary>
    [KernelFunction, Description("使用 HMAC-SHA256 对消息进行签名，返回 Base64 或 Hex 格式")]
    public string HmacSha256Sign(
        [Description("要签名的消息")] string message,
        [Description("HMAC 密钥（支持 Base64 或 UTF-8 字符串）")] string key,
        [Description("输出格式（base64 或 hex，默认 base64）")] string outputFormat = "base64")
    {
        var keyBytes = TryParseBase64(key) ?? Encoding.UTF8.GetBytes(key);
        var messageBytes = Encoding.UTF8.GetBytes(message);

        var hash = HMACSHA256.HashData(keyBytes, messageBytes);

        return outputFormat.ToLowerInvariant() switch
        {
            "hex" => Convert.ToHexString(hash).ToLowerInvariant(),
            "hex-upper" or "HEX" => Convert.ToHexString(hash),
            _ => Convert.ToBase64String(hash)
        };
    }

    /// <summary>
    /// HMAC-SHA256 签名验证
    /// </summary>
    [KernelFunction, Description("验证 HMAC-SHA256 签名是否正确")]
    public bool HmacSha256Verify(
        [Description("原始消息")] string message,
        [Description("HMAC 密钥")] string key,
        [Description("待验证的签名（Base64 或 Hex）")] string signature)
    {
        var expectedBase64 = HmacSha256Sign(message, key, "base64");
        var expectedHex = HmacSha256Sign(message, key, "hex");

        return signature.Equals(expectedBase64, StringComparison.Ordinal) ||
               signature.Equals(expectedHex, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// SHA256 哈希
    /// </summary>
    [KernelFunction, Description("计算 SHA256 哈希值")]
    public string Sha256Hash(
        [Description("要哈希的内容")] string content,
        [Description("输出格式：base64 或 hex，默认 hex")] string outputFormat = "hex")
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var hash = SHA256.HashData(bytes);

        return outputFormat.ToLowerInvariant() switch
        {
            "base64" => Convert.ToBase64String(hash),
            _ => Convert.ToHexString(hash).ToLowerInvariant()
        };
    }

    /// <summary>
    /// MD5 哈希（仅用于兼容旧系统，不推荐用于安全场景）
    /// </summary>
    [KernelFunction, Description("计算 MD5 哈希值（仅用于兼容旧系统）")]
    public string Md5Hash(
        [Description("要哈希的内容")] string content,
        [Description("输出格式：base64 或 hex，默认 hex")] string outputFormat = "hex")
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var hash = MD5.HashData(bytes);

        return outputFormat.ToLowerInvariant() switch
        {
            "base64" => Convert.ToBase64String(hash),
            _ => Convert.ToHexString(hash).ToLowerInvariant()
        };
    }

    #endregion

    #region 密钥生成和 API 签名

    /// <summary>
    /// 生成随机密钥
    /// </summary>
    [KernelFunction, Description("生成指定长度的随机密钥")]
    public string GenerateRandomKey(
        [Description("密钥长度（字节），默认32（256位）")] int length = 32,
        [Description("输出格式：base64 或 hex，默认 base64")] string outputFormat = "base64")
    {
        var bytes = RandomNumberGenerator.GetBytes(length);

        return outputFormat.ToLowerInvariant() switch
        {
            "hex" => Convert.ToHexString(bytes).ToLowerInvariant(),
            _ => Convert.ToBase64String(bytes)
        };
    }

    /// <summary>
    /// 生成带时间戳签名（适用于 API 签名模式）
    /// </summary>
    [KernelFunction, Description("生成带时间戳的 API 签名（格式：HMAC-SHA256(method + path + timestamp + body)）")]
    public string GenerateApiSignature(
        [Description("HTTP 方法（GET/POST等）")] string method,
        [Description("请求路径（如 /api/v1/users）")] string path,
        [Description("HMAC 密钥")] string secretKey,
        [Description("请求体（可选，GET 请求留空）")] string? body = null,
        [Description("时间戳（Unix 秒），留空则使用当前时间")] long? timestamp = null)
    {
        var ts = timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var message = $"{method.ToUpperInvariant()}\n{path}\n{ts}\n{body ?? ""}";
        var signature = HmacSha256Sign(message, secretKey, "base64");

        return System.Text.Json.JsonSerializer.Serialize(new
        {
            timestamp = ts,
            signature
        });
    }

    #endregion

    #region Base64 编解码

    /// <summary>
    /// Base64 编码
    /// </summary>
    [KernelFunction, Description("将文本进行 Base64 编码")]
    public string Base64Encode([Description("要编码的文本")] string text)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>
    /// Base64 解码
    /// </summary>
    [KernelFunction, Description("将 Base64 编码的文本解码")]
    public string Base64Decode([Description("Base64 编码的文本")] string base64Text)
    {
        return Encoding.UTF8.GetString(Convert.FromBase64String(base64Text));
    }

    /// <summary>
    /// URL 编码
    /// </summary>
    [KernelFunction, Description("将文本进行 URL 编码")]
    public string UrlEncode([Description("要编码的文本")] string text)
    {
        return Uri.EscapeDataString(text);
    }

    /// <summary>
    /// URL 解码
    /// </summary>
    [KernelFunction, Description("将 URL 编码的文本解码")]
    public string UrlDecode([Description("URL 编码的文本")] string text)
    {
        return Uri.UnescapeDataString(text);
    }

    #endregion

    #region 辅助方法

    private static byte[] ParseKeyOrIv(string input, int minLength, int maxLength)
    {
        // 尝试 Base64
        var bytes = TryParseBase64(input);
        if (bytes != null)
        {
            if (bytes.Length >= minLength && bytes.Length <= maxLength)
                return bytes;
        }

        // UTF-8 字符串
        bytes = Encoding.UTF8.GetBytes(input);
        if (bytes.Length >= minLength && bytes.Length <= maxLength)
            return bytes;

        // 尝试 Hex
        bytes = TryParseHex(input);
        if (bytes != null && bytes.Length >= minLength && bytes.Length <= maxLength)
            return bytes;

        throw new ArgumentException($"密钥/IV 长度必须在 {minLength}-{maxLength} 字节之间，当前: {Encoding.UTF8.GetBytes(input).Length}");
    }

    private static byte[]? TryParseBase64(string input)
    {
        try
        {
            if (input.Length % 4 == 0 && input.All(c => char.IsLetterOrDigit(c) || c == '+' || c == '/' || c == '='))
            {
                return Convert.FromBase64String(input);
            }
        }
        catch { }
        return null;
    }

    private static byte[]? TryParseHex(string input)
    {
        try
        {
            if (input.Length % 2 == 0 && input.All(c => char.IsDigit(c) || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
            {
                return Convert.FromHexString(input);
            }
        }
        catch { }
        return null;
    }

    #endregion
}
