using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AIDs.Mcp;

/// <summary>
/// 加密工具 MCP 服务 - 提供 AES 加密/解密和 HMACSHA256 签名等功能
/// 可以作为内置 MCP 服务动态加载
/// </summary>
public sealed class CryptoMcpTools
{
    /// <summary>
    /// 注册所有加密工具到 MCP 服务器
    /// </summary>
    public static InProcessMcpServer RegisterTools(InProcessMcpServer server)
    {
        // AES-CBC 加密
        server.AddTool(
            name: "crypto.aes_encrypt",
            description: "使用 AES-CBC 模式加密文本，返回 Base64 编码的密文。参数：plainText(明文), key(密钥16/24/32字节), iv(可选,16字节IV)",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "plainText": { "type": "string", "description": "要加密的明文" },
                    "key": { "type": "string", "description": "AES密钥(16/24/32字节)，支持Base64或UTF-8" },
                    "iv": { "type": "string", "description": "初始向量IV(16字节)，留空则自动生成并附加到密文前" }
                },
                "required": ["plainText", "key"]
            }
            """).RootElement,
            handler: AesEncryptAsync
        );

        // AES-CBC 解密
        server.AddTool(
            name: "crypto.aes_decrypt",
            description: "使用 AES-CBC 模式解密 Base64 编码的密文。参数：cipherText(密文), key(密钥), iv(可选)",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "cipherText": { "type": "string", "description": "Base64编码的密文" },
                    "key": { "type": "string", "description": "AES密钥" },
                    "iv": { "type": "string", "description": "初始向量IV，如果IV附加在密文前则留空" }
                },
                "required": ["cipherText", "key"]
            }
            """).RootElement,
            handler: AesDecryptAsync
        );

        // HMAC-SHA256 签名
        server.AddTool(
            name: "crypto.hmac_sha256",
            description: "使用 HMAC-SHA256 对消息进行签名。参数：message(消息), key(密钥), format(输出格式:base64/hex)",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "message": { "type": "string", "description": "要签名的消息" },
                    "key": { "type": "string", "description": "HMAC密钥" },
                    "format": { "type": "string", "description": "输出格式：base64 或 hex，默认 base64" }
                },
                "required": ["message", "key"]
            }
            """).RootElement,
            handler: HmacSha256Async
        );

        // SHA256 哈希
        server.AddTool(
            name: "crypto.sha256",
            description: "计算 SHA256 哈希值。参数：content(内容), format(输出格式:base64/hex)",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "content": { "type": "string", "description": "要哈希的内容" },
                    "format": { "type": "string", "description": "输出格式：base64 或 hex，默认 hex" }
                },
                "required": ["content"]
            }
            """).RootElement,
            handler: Sha256Async
        );

        // MD5 哈希
        server.AddTool(
            name: "crypto.md5",
            description: "计算 MD5 哈希值（仅用于兼容旧系统）。参数：content(内容), format(输出格式)",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "content": { "type": "string", "description": "要哈希的内容" },
                    "format": { "type": "string", "description": "输出格式：base64 或 hex，默认 hex" }
                },
                "required": ["content"]
            }
            """).RootElement,
            handler: Md5Async
        );

        // 生成随机密钥
        server.AddTool(
            name: "crypto.generate_key",
            description: "生成指定长度的随机密钥。参数：length(字节长度), format(输出格式)",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "length": { "type": "integer", "description": "密钥长度（字节），默认32" },
                    "format": { "type": "string", "description": "输出格式：base64 或 hex，默认 base64" }
                },
                "required": []
            }
            """).RootElement,
            handler: GenerateKeyAsync
        );

        // 生成 API 签名
        server.AddTool(
            name: "crypto.api_signature",
            description: "生成带时间戳的 API 签名，格式：HMAC-SHA256(method + path + timestamp + body)",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "method": { "type": "string", "description": "HTTP方法（GET/POST等）" },
                    "path": { "type": "string", "description": "请求路径" },
                    "secretKey": { "type": "string", "description": "HMAC密钥" },
                    "body": { "type": "string", "description": "请求体（可选）" },
                    "timestamp": { "type": "integer", "description": "Unix时间戳（秒），留空使用当前时间" }
                },
                "required": ["method", "path", "secretKey"]
            }
            """).RootElement,
            handler: ApiSignatureAsync
        );

        // Base64 编码
        server.AddTool(
            name: "crypto.base64_encode",
            description: "将文本进行 Base64 编码",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "text": { "type": "string", "description": "要编码的文本" }
                },
                "required": ["text"]
            }
            """).RootElement,
            handler: Base64EncodeAsync
        );

        // Base64 解码
        server.AddTool(
            name: "crypto.base64_decode",
            description: "将 Base64 编码的文本解码",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "text": { "type": "string", "description": "Base64编码的文本" }
                },
                "required": ["text"]
            }
            """).RootElement,
            handler: Base64DecodeAsync
        );

        // URL 编码
        server.AddTool(
            name: "crypto.url_encode",
            description: "将文本进行 URL 编码",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "text": { "type": "string", "description": "要编码的文本" }
                },
                "required": ["text"]
            }
            """).RootElement,
            handler: args => Task.FromResult<object>(new { 
                encoded = Uri.EscapeDataString(args.GetProperty("text").GetString() ?? "") 
            })
        );

        // URL 解码
        server.AddTool(
            name: "crypto.url_decode",
            description: "将 URL 编码的文本解码",
            inputSchema: JsonDocument.Parse("""
            {
                "type": "object",
                "properties": {
                    "text": { "type": "string", "description": "URL编码的文本" }
                },
                "required": ["text"]
            }
            """).RootElement,
            handler: args => Task.FromResult<object>(new { 
                decoded = Uri.UnescapeDataString(args.GetProperty("text").GetString() ?? "") 
            })
        );

        return server;
    }

    /// <summary>
    /// 创建一个包含所有加密工具的 MCP 服务器
    /// </summary>
    public static InProcessMcpServer CreateServer()
    {
        var server = new InProcessMcpServer();
        return RegisterTools(server);
    }

    #region 工具处理器

    private static Task<object> AesEncryptAsync(JsonElement args)
    {
        try
        {
            var plainText = args.GetProperty("plainText").GetString() ?? "";
            var key = args.GetProperty("key").GetString() ?? "";
            var iv = args.TryGetProperty("iv", out var ivProp) ? ivProp.GetString() : null;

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

            string result;
            if (prependIv)
            {
                var combined = new byte[ivBytes.Length + cipherBytes.Length];
                Buffer.BlockCopy(ivBytes, 0, combined, 0, ivBytes.Length);
                Buffer.BlockCopy(cipherBytes, 0, combined, ivBytes.Length, cipherBytes.Length);
                result = Convert.ToBase64String(combined);
            }
            else
            {
                result = Convert.ToBase64String(cipherBytes);
            }

            return Task.FromResult<object>(new { 
                success = true, 
                cipherText = result,
                ivPrepended = prependIv
            });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object>(new { success = false, error = ex.Message });
        }
    }

    private static Task<object> AesDecryptAsync(JsonElement args)
    {
        try
        {
            var cipherText = args.GetProperty("cipherText").GetString() ?? "";
            var key = args.GetProperty("key").GetString() ?? "";
            var iv = args.TryGetProperty("iv", out var ivProp) ? ivProp.GetString() : null;

            var keyBytes = ParseKeyOrIv(key, 16, 32);
            var cipherBytes = Convert.FromBase64String(cipherText);
            byte[] ivBytes;
            byte[] actualCipher;

            if (string.IsNullOrEmpty(iv))
            {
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
            var plainText = Encoding.UTF8.GetString(plainBytes);

            return Task.FromResult<object>(new { success = true, plainText });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object>(new { success = false, error = ex.Message });
        }
    }

    private static Task<object> HmacSha256Async(JsonElement args)
    {
        try
        {
            var message = args.GetProperty("message").GetString() ?? "";
            var key = args.GetProperty("key").GetString() ?? "";
            var format = args.TryGetProperty("format", out var formatProp) 
                ? formatProp.GetString() ?? "base64" 
                : "base64";

            var keyBytes = TryParseBase64(key) ?? Encoding.UTF8.GetBytes(key);
            var messageBytes = Encoding.UTF8.GetBytes(message);
            var hash = HMACSHA256.HashData(keyBytes, messageBytes);

            var signature = format.ToLowerInvariant() switch
            {
                "hex" => Convert.ToHexString(hash).ToLowerInvariant(),
                "hex-upper" => Convert.ToHexString(hash),
                _ => Convert.ToBase64String(hash)
            };

            return Task.FromResult<object>(new { success = true, signature, format });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object>(new { success = false, error = ex.Message });
        }
    }

    private static Task<object> Sha256Async(JsonElement args)
    {
        try
        {
            var content = args.GetProperty("content").GetString() ?? "";
            var format = args.TryGetProperty("format", out var formatProp) 
                ? formatProp.GetString() ?? "hex" 
                : "hex";

            var bytes = Encoding.UTF8.GetBytes(content);
            var hash = SHA256.HashData(bytes);

            var result = format.ToLowerInvariant() switch
            {
                "base64" => Convert.ToBase64String(hash),
                _ => Convert.ToHexString(hash).ToLowerInvariant()
            };

            return Task.FromResult<object>(new { success = true, hash = result, format });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object>(new { success = false, error = ex.Message });
        }
    }

    private static Task<object> Md5Async(JsonElement args)
    {
        try
        {
            var content = args.GetProperty("content").GetString() ?? "";
            var format = args.TryGetProperty("format", out var formatProp) 
                ? formatProp.GetString() ?? "hex" 
                : "hex";

            var bytes = Encoding.UTF8.GetBytes(content);
            var hash = MD5.HashData(bytes);

            var result = format.ToLowerInvariant() switch
            {
                "base64" => Convert.ToBase64String(hash),
                _ => Convert.ToHexString(hash).ToLowerInvariant()
            };

            return Task.FromResult<object>(new { success = true, hash = result, format });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object>(new { success = false, error = ex.Message });
        }
    }

    private static Task<object> GenerateKeyAsync(JsonElement args)
    {
        try
        {
            var length = args.TryGetProperty("length", out var lengthProp) 
                ? lengthProp.GetInt32() 
                : 32;
            var format = args.TryGetProperty("format", out var formatProp) 
                ? formatProp.GetString() ?? "base64" 
                : "base64";

            var bytes = RandomNumberGenerator.GetBytes(length);

            var key = format.ToLowerInvariant() switch
            {
                "hex" => Convert.ToHexString(bytes).ToLowerInvariant(),
                _ => Convert.ToBase64String(bytes)
            };

            return Task.FromResult<object>(new { success = true, key, length, format });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object>(new { success = false, error = ex.Message });
        }
    }

    private static Task<object> ApiSignatureAsync(JsonElement args)
    {
        try
        {
            var method = args.GetProperty("method").GetString() ?? "GET";
            var path = args.GetProperty("path").GetString() ?? "/";
            var secretKey = args.GetProperty("secretKey").GetString() ?? "";
            var body = args.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() : null;
            var timestamp = args.TryGetProperty("timestamp", out var tsProp) 
                ? tsProp.GetInt64() 
                : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            var message = $"{method.ToUpperInvariant()}\n{path}\n{timestamp}\n{body ?? ""}";
            var keyBytes = TryParseBase64(secretKey) ?? Encoding.UTF8.GetBytes(secretKey);
            var messageBytes = Encoding.UTF8.GetBytes(message);
            var hash = HMACSHA256.HashData(keyBytes, messageBytes);
            var signature = Convert.ToBase64String(hash);

            return Task.FromResult<object>(new { 
                success = true, 
                timestamp, 
                signature,
                signedMessage = message 
            });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object>(new { success = false, error = ex.Message });
        }
    }

    private static Task<object> Base64EncodeAsync(JsonElement args)
    {
        try
        {
            var text = args.GetProperty("text").GetString() ?? "";
            var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
            return Task.FromResult<object>(new { success = true, encoded });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object>(new { success = false, error = ex.Message });
        }
    }

    private static Task<object> Base64DecodeAsync(JsonElement args)
    {
        try
        {
            var text = args.GetProperty("text").GetString() ?? "";
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(text));
            return Task.FromResult<object>(new { success = true, decoded });
        }
        catch (Exception ex)
        {
            return Task.FromResult<object>(new { success = false, error = ex.Message });
        }
    }

    #endregion

    #region 辅助方法

    private static byte[] ParseKeyOrIv(string input, int minLength, int maxLength)
    {
        var bytes = TryParseBase64(input);
        if (bytes != null && bytes.Length >= minLength && bytes.Length <= maxLength)
            return bytes;

        bytes = Encoding.UTF8.GetBytes(input);
        if (bytes.Length >= minLength && bytes.Length <= maxLength)
            return bytes;

        bytes = TryParseHex(input);
        if (bytes != null && bytes.Length >= minLength && bytes.Length <= maxLength)
            return bytes;

        throw new ArgumentException($"密钥/IV 长度必须在 {minLength}-{maxLength} 字节之间");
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
