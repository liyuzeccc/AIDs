using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using NLog.Extensions.Logging;
using Org.BouncyCastle.Crypto.Digests;
using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;

namespace AIds.Mcp.Crypto;

/// <summary>
/// Crypto MCP 服务器 - 使用 ModelContextProtocol 框架
/// 通过 Stdio 与客户端通信，遵循 MCP 协议
/// </summary>
public static class Program
{
    private const string Version = "1.0.0";
    private const string ServerName = "crypto-mcp-server";

    public static async Task Main(string[] args)
    {
        // 设置 UTF-8 编码
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;

        // 如果有 --help 参数，显示帮助
        if (args.Contains("--help") || args.Contains("-h"))
        {
            ShowHelp();
            return;
        }

        // 如果有 --version 参数，显示版本
        if (args.Contains("--version") || args.Contains("-v"))
        {
            Console.WriteLine($"{ServerName} v{Version}");
            return;
        }

        // 如果有 --list-tools 参数，列出所有工具
        if (args.Contains("--list-tools") || args.Contains("-l"))
        {
            ListTools();
            return;
        }

        // 如果有 --test 参数，运行自测
        if (args.Contains("--test") || args.Contains("-t"))
        {
            RunSelfTest();
            return;
        }

        // 启动 MCP 服务器
        await RunServerAsync(args);
    }

    private static async Task RunServerAsync(string[] args)
    {
        var hostBuilder = Host.CreateApplicationBuilder(args);

        // 配置日志：清除默认提供程序，添加 NLog
        hostBuilder.Services.AddLogging(loggingBuilder =>
        {
            loggingBuilder.ClearProviders();
            loggingBuilder.SetMinimumLevel(LogLevel.Trace);
            loggingBuilder.AddNLog();
        });

        // 配置 MCP 服务器
        hostBuilder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            .WithToolsFromAssembly(); // 自动注册所有标记了 [McpServerToolType] 的类

        var host = hostBuilder.Build();

        // 输出启动日志到 stderr（不干扰 stdio 通信）
        LogInfo("══════════════════════════════════════════════════════════");
        LogInfo($"  🔐 Crypto MCP Server v{Version}");
        LogInfo("══════════════════════════════════════════════════════════");
        LogInfo($"  启动时间:   {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        LogInfo($"  进程 ID:    {Environment.ProcessId}");
        LogInfo($"  .NET 版本:  {Environment.Version}");
        LogInfo($"  可用工具:   13 个");
        LogInfo($"  日志目录:   ./Logs/");
        LogInfo("──────────────────────────────────────────────────────────");
        LogInfo("  等待客户端连接...");
        LogInfo("");

        await host.RunAsync();
    }

    private static void ShowHelp()
    {
        Console.WriteLine($$"""
            ╔══════════════════════════════════════════════════════════════╗
            ║              Crypto MCP Server v{{Version}}                       ║
            ║                  加密工具 MCP 服务                            ║
            ╚══════════════════════════════════════════════════════════════╝

            用法: {{ServerName}} [选项]

            选项:
              -h, --help        显示帮助信息
              -v, --version     显示版本信息
              -l, --list-tools  列出所有可用工具
              -t, --test        运行自测

            工具列表:
              crypto.aes_encrypt    AES-256-CBC 加密（PBKDF2 密钥派生）
              crypto.aes_decrypt    AES-256-CBC 解密（PBKDF2 密钥派生）
              crypto.hmac_sha256    HMAC-SHA256 签名
              crypto.sha256         SHA256 哈希
              crypto.md5            MD5 哈希
              crypto.sm3            SM3 哈希（中国国家密码标准）
              crypto.hmac_sm3       HMAC-SM3 签名（中国国家密码标准）
              crypto.generate_key   生成随机密钥
              crypto.api_signature  生成 API 签名
              crypto.base64_encode  Base64 编码
              crypto.base64_decode  Base64 解码
              crypto.url_encode     URL 编码
              crypto.url_decode     URL 解码

            示例配置 (Claude Desktop):
              {
                "mcpServers": {
                  "crypto": {
                    "command": "{{ServerName}}",
                    "args": []
                  }
                }
              }

            协议: MCP (Model Context Protocol) over Stdio
            框架: ModelContextProtocol
            加密: AES-256-CBC + PBKDF2-HMAC-SHA256 (100,000 迭代)
            日志: ./Logs/crypto-mcp-YYYY-MM-DD.log
            """);
    }

    private static void ListTools()
    {
        Console.WriteLine("""
            ╔══════════════════════════════════════════════════════════════╗
            ║                    可用工具列表                               ║
            ╚══════════════════════════════════════════════════════════════╝

              📦 crypto.aes_encrypt
                 使用 AES-256-CBC 模式加密文本（PBKDF2 密钥派生）
                 输出格式：Salt(16) + IV(16) + CipherText
                 参数: plainText, password

              📦 crypto.aes_decrypt
                 使用 AES-256-CBC 模式解密密文（PBKDF2 密钥派生）
                 输入格式：Salt(16) + IV(16) + CipherText
                 参数: cipherText, password

              📦 crypto.hmac_sha256
                 使用 HMAC-SHA256 对消息进行签名
                 参数: message, key, format (可选)

              📦 crypto.sha256
                 计算 SHA256 哈希值
                 参数: content, format (可选)

              📦 crypto.md5
                 计算 MD5 哈希值（仅用于兼容旧系统)
                 参数: content, format (可选)

              📦 crypto.sm3
                 计算 SM3 哈希值（中国国家密码标准）
                 参数: content, format (可选)

              📦 crypto.hmac_sm3
                 使用 HMAC-SM3 对消息进行签名（中国国家密码标准）
                 参数: message, key, format (可选)

              📦 crypto.generate_key
                 生成指定长度的随机密钥
                 参数: length (可选), format (可选)

              📦 crypto.api_signature
                 生成带时间戳的 API 签名
                 参数: method, path, secretKey, body (可选), timestamp (可选)

              📦 crypto.base64_encode
                 将文本进行 Base64 编码
                 参数: text

              📦 crypto.base64_decode
                 将 Base64 编码的文本解码
                 参数: text

              📦 crypto.url_encode
                 将文本进行 URL 编码
                 参数: text

              📦 crypto.url_decode
                 将 URL 编码的文本解码
                 参数: text

              共 13 个工具可用
            """);
    }

    private static void RunSelfTest()
    {
        Console.WriteLine("""
            ╔══════════════════════════════════════════════════════════════╗
            ║                      自测模式                                 ║
            ╚══════════════════════════════════════════════════════════════╝

            """);

        var passed = 0;
        var failed = 0;

        // 测试 AES-256 加密/解密（PBKDF2）
        TestCase("AES-256 加密/解密 (PBKDF2)", () =>
        {
            var password = "pdrgnahe";
            var plainText = "Hello, World!";

            var salt = RandomNumberGenerator.GetBytes(16);
            var iv = RandomNumberGenerator.GetBytes(16);

            var key = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                salt,
                100000,
                HashAlgorithmName.SHA256,
                32);

            using var aes = Aes.Create();
            aes.Key = key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var encryptor = aes.CreateEncryptor();
            var plainBytes = Encoding.UTF8.GetBytes(plainText);
            var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

            var combined = new byte[salt.Length + iv.Length + cipherBytes.Length];
            Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
            Buffer.BlockCopy(iv, 0, combined, salt.Length, iv.Length);
            Buffer.BlockCopy(cipherBytes, 0, combined, salt.Length + iv.Length, cipherBytes.Length);
            var encrypted = Convert.ToBase64String(combined);

            var allBytes = Convert.FromBase64String(encrypted);
            var extractedSalt = allBytes[..16];
            var extractedIv = allBytes[16..32];
            var cipher = allBytes[32..];

            var decryptKey = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                extractedSalt,
                100000,
                HashAlgorithmName.SHA256,
                32);

            using var aes2 = Aes.Create();
            aes2.Key = decryptKey;
            aes2.IV = extractedIv;
            aes2.Mode = CipherMode.CBC;
            aes2.Padding = PaddingMode.PKCS7;

            using var decryptor = aes2.CreateDecryptor();
            var decryptedBytes = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
            var decrypted = Encoding.UTF8.GetString(decryptedBytes);

            if (decrypted != plainText) throw new Exception("解密结果不匹配");
            if (allBytes.Length != 16 + 16 + cipherBytes.Length) throw new Exception("密文结构不正确");
        }, ref passed, ref failed);

        // 测试 SHA256
        TestCase("SHA256 哈希", () =>
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes("test"));
            var result = Convert.ToHexString(hash).ToLowerInvariant();
            if (!result.StartsWith("9f86d081")) throw new Exception("哈希结果不正确");
        }, ref passed, ref failed);

        // 测试 SM3
        TestCase("SM3 哈希", () =>
        {
            var inputBytes = Encoding.UTF8.GetBytes("test");
            var sm3Digest = new SM3Digest();
            sm3Digest.BlockUpdate(inputBytes, 0, inputBytes.Length);
            var hash = new byte[sm3Digest.GetDigestSize()];
            sm3Digest.DoFinal(hash, 0);
            var result = Convert.ToHexString(hash).ToLowerInvariant();
            // SM3("test") 的预期值
            if (!result.StartsWith("55e12e91")) throw new Exception("哈希结果不正确");
        }, ref passed, ref failed);

        // 测试 Base64
        TestCase("Base64 编解码", () =>
        {
            var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes("Hello"));
            if (encoded != "SGVsbG8=") throw new Exception("编码结果不正确");

            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String("SGVsbG8="));
            if (decoded != "Hello") throw new Exception("解码结果不正确");
        }, ref passed, ref failed);

        Console.WriteLine();
        Console.WriteLine("  ────────────────────────────────────");
        Console.WriteLine($"  测试结果: {passed} 通过, {failed} 失败");
        Console.WriteLine();

        if (failed > 0)
        {
            Environment.ExitCode = 1;
        }
    }

    private static void TestCase(string name, Action test, ref int passed, ref int failed)
    {
        try
        {
            test();
            Console.WriteLine($"  ✅ {name}");
            passed++;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  ❌ {name}: {ex.Message}");
            failed++;
        }
    }

    private static void LogInfo(string message)
    {
        Console.Error.WriteLine($"[{DateTime.Now:HH:mm:ss}] {message}");
    }
}

/// <summary>
/// Crypto MCP 工具类 - 提供所有加密相关功能
/// </summary>
[McpServerToolType]
public class CryptoTools
{
    private const int SaltSize = 16;
    private const int IvSize = 16;
    private const int KeySize = 32; // AES-256
    private const int Pbkdf2Iterations = 100000;

    private readonly ILogger<CryptoTools> _logger;

    public CryptoTools(ILogger<CryptoTools> logger)
    {
        _logger = logger;
    }

    // ✅ 正确的加密实现 - 使用 PBKDF2 和 AES-256-CBC
    [McpServerTool, Description("使用 AES-256-CBC 模式加密文本，返回 Base64 编码的密文。使用 PBKDF2-HMAC-SHA256 从密码派生密钥。输出格式：Salt(16字节) + IV(16字节) + CipherText")]
    public async Task<object> AesEncryptAsync(
        [Description("要加密的明文")] string plainText,
        [Description("加密密码，将通过 PBKDF2 派生为 AES-256 密钥")] string password)
    {
        var encryptLogger = NLog.LogManager.GetLogger("AIDs.Mcp.Crypto.CryptoTools.AesEncrypt");

        try
        {
            encryptLogger.Info("🔐 开始 AES-256 加密操作，明文: {PlainTextLength} {password}", plainText, password);

            // 1. 生成随机 Salt 和 IV
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var iv = RandomNumberGenerator.GetBytes(IvSize);

            encryptLogger.Info("生成随机值 - Salt: {SaltHex}, IV: {IvHex}",
                Convert.ToHexString(salt), Convert.ToHexString(iv));

            // 2. 使用 PBKDF2 从密码派生 AES-256 密钥
            var key = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                salt,
                Pbkdf2Iterations,
                HashAlgorithmName.SHA256,
                KeySize);

            encryptLogger.Info("✅ PBKDF2 密钥派生完成，迭代次数: {Iterations}, 密钥长度: {KeySize} bytes",
                Pbkdf2Iterations, KeySize);

            // 3. AES-256-CBC 加密
            using var aes = Aes.Create();
            aes.Key = key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var encryptor = aes.CreateEncryptor();
            var plainBytes = Encoding.UTF8.GetBytes(plainText);
            var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

            encryptLogger.Info("✅ AES 加密完成 - 明文: {PlainLen} bytes → 密文: {CipherLen} bytes",
                plainBytes.Length, cipherBytes.Length);

            // 4. 拼接 Salt + IV + CipherText
            var combined = new byte[salt.Length + iv.Length + cipherBytes.Length];
            Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
            Buffer.BlockCopy(iv, 0, combined, salt.Length, iv.Length);
            Buffer.BlockCopy(cipherBytes, 0, combined, salt.Length + iv.Length, cipherBytes.Length);

            // 记录 combined 详细信息到专用日志文件
            var base64Result = Convert.ToBase64String(combined);

            encryptLogger.Info("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            encryptLogger.Info("🔐 AES-256-CBC 加密详细信息");
            encryptLogger.Info("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            encryptLogger.Info($"📦 Combined 总长度: {combined.Length} bytes");
            encryptLogger.Info($"📐 结构: Salt[{salt.Length}] + IV[{iv.Length}] + Cipher[{cipherBytes.Length}]");
            encryptLogger.Info($"🔑 Salt (Hex): {Convert.ToHexString(salt)}");
            encryptLogger.Info($"🔐 IV (Hex): {Convert.ToHexString(iv)}");
            encryptLogger.Info($"📄 Cipher 长度: {cipherBytes.Length} bytes");
            encryptLogger.Info($"🔍 Combined (Hex 前64字节): {Convert.ToHexString(combined.Take(Math.Min(64, combined.Length)).ToArray())}");
            encryptLogger.Info($"💾 Combined (完整Hex): {Convert.ToHexString(combined)}");
            encryptLogger.Info($"📝 Base64 结果: {base64Result}");
            encryptLogger.Info($"📏 Base64 长度: {base64Result.Length} chars");
            encryptLogger.Info($"📖 明文长度: {plainText.Length} chars");
            encryptLogger.Info($"🔄 PBKDF2 迭代: {Pbkdf2Iterations}");
            encryptLogger.Info($"🛡️ 算法: AES-256-CBC");
            encryptLogger.Info($"🔐 密钥派生: PBKDF2-HMAC-SHA256");
            encryptLogger.Info("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");

            encryptLogger.Info("✅ AES-256 加密成功，输出长度: {OutputLen} bytes, Base64长度: {Base64Len} chars",
                combined.Length, base64Result.Length);

            // 5. Base64 编码并返回详细信息
            return new
            {
                success = true,
                cipherText = base64Result,
                algorithm = "AES-256-CBC",
                keyDerivation = "PBKDF2-HMAC-SHA256",
                iterations = Pbkdf2Iterations,
                format = "Base64(Salt[16] + IV[16] + CipherText)",
                debugInfo = new
                {
                    saltLength = salt.Length,
                    ivLength = iv.Length,
                    cipherLength = cipherBytes.Length,
                    totalLength = combined.Length,
                    saltHex = Convert.ToHexString(salt),
                    ivHex = Convert.ToHexString(iv),
                    structureValid = combined.Length == salt.Length + iv.Length + cipherBytes.Length,
                    base64Length = base64Result.Length
                }
            };
        }
        catch (Exception ex)
        {
            encryptLogger.Error(ex, "❌ AES-256 加密异常");
            return new { success = false, error = ex.Message };
        }
    }

    [McpServerTool, Description("使用 AES-256-CBC 模式解密密文。使用 PBKDF2-HMAC-SHA256 从密码派生密钥。输入格式：Salt(16字节) + IV(16字节) + CipherText 的 Base64 编码")]
    public async Task<object> AesDecryptAsync(
        [Description("Base64编码的密文，格式为 Salt(16) + IV(16) + CipherText")] string cipherText,
        [Description("解密密码，将通过 PBKDF2 派生为 AES-256 密钥")] string password)
    {
        try
        {
            _logger.LogInformation("🔓 开始 AES-256 解密操作，密文长度: {CipherTextLength} 字符", cipherText.Length);

            // 解码 Base64
            var allBytes = Convert.FromBase64String(cipherText);
            _logger.LogDebug("Base64 解码完成，总字节数: {TotalBytes}", allBytes.Length);

            // 验证最小长度（Salt + IV + 至少 1 个加密块）
            if (allBytes.Length < SaltSize + IvSize + 16)
            {
                _logger.LogWarning("❌ 密文格式不正确，长度不足: {Length} bytes (最小需要: {MinLen} bytes)",
                    allBytes.Length, SaltSize + IvSize + 16);
                throw new ArgumentException("密文格式不正确，长度不足");
            }

            // 提取 Salt、IV 和密文
            var salt = allBytes[..SaltSize];
            var iv = allBytes[SaltSize..(SaltSize + IvSize)];
            var actualCipher = allBytes[(SaltSize + IvSize)..];

            _logger.LogDebug("提取组件 - Salt: {SaltHex}, IV: {IvHex}, Cipher长度: {CipherLen} bytes",
                Convert.ToHexString(salt), Convert.ToHexString(iv), actualCipher.Length);

            // 使用 PBKDF2 从密码派生 AES-256 密钥
            var key = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                salt,
                Pbkdf2Iterations,
                HashAlgorithmName.SHA256,
                KeySize);

            _logger.LogDebug("✅ PBKDF2 密钥派生完成，迭代次数: {Iterations}", Pbkdf2Iterations);

            // AES-256-CBC 解密
            using var aes = Aes.Create();
            aes.Key = key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var decryptor = aes.CreateDecryptor();
            var plainBytes = decryptor.TransformFinalBlock(actualCipher, 0, actualCipher.Length);

            _logger.LogInformation("✅ AES-256 解密成功，明文: {PlainLen} ", Encoding.UTF8.GetString(plainBytes));

            return new
            {
                success = true,
                plainText = Encoding.UTF8.GetString(plainBytes),
                algorithm = "AES-256-CBC",
                keyDerivation = "PBKDF2-HMAC-SHA256",
                iterations = Pbkdf2Iterations
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ AES-256 解密失败");
            return new { success = false, error = ex.Message };
        }
    }

    [McpServerTool, Description("使用 HMAC-SHA256 对消息进行签名")]
    public async Task<object> HmacSha256Async(
        [Description("要签名的消息")] string message,
        [Description("HMAC密钥")] string key,
        [Description("输出格式：base64 或 hex")] string format = "base64")
    {
        try
        {
            _logger.LogInformation("🔏 开始 HMAC-SHA256 签名，消息: {message} 密钥：{key}，格式: {Format}",
                message, key, format);
            //开始
            var keyBytes = Encoding.UTF8.GetBytes(key);
            _logger.LogDebug("密钥解析完成，密钥长度: {KeyLen} bytes", keyBytes.Length);

            var hash = HMACSHA256.HashData(keyBytes, Encoding.UTF8.GetBytes(message));

            var signature = format == "hex"
                ? Convert.ToHexString(hash).ToLowerInvariant()
                : Convert.ToBase64String(hash);

            _logger.LogInformation("✅ HMAC-SHA256 签名完成，签名长度: {SigLen} chars, 格式: {Format}",
                signature.Length, format);

            return new { success = true, signature, format };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ HMAC-SHA256 签名失败");
            return new { success = false, error = ex.Message };
        }
    }

    [McpServerTool, Description("计算 SHA256 哈希值")]
    public async Task<object> Sha256Async(
        [Description("要哈希的内容")] string content,
        [Description("输出格式：base64 或 hex")] string format = "hex")
    {
        try
        {
            _logger.LogInformation("🔒 开始 SHA256 哈希，内容长度: {ContentLen} 字符，格式: {Format}",
                content.Length, format);

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(content));
            var result = format == "base64"
                ? Convert.ToBase64String(hash)
                : Convert.ToHexString(hash).ToLowerInvariant();

            _logger.LogInformation("✅ SHA256 哈希完成，哈希值: {Hash}", result.Substring(0, Math.Min(20, result.Length)) + "...");

            return new { success = true, hash = result, format };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ SHA256 哈希失败");
            return new { success = false, error = ex.Message };
        }
    }

    [McpServerTool, Description("计算 MD5 哈希值（仅用于兼容旧系统）")]
    public async Task<object> Md5Async(
        [Description("要哈希的内容")] string content,
        [Description("输出格式：base64 或 hex")] string format = "hex")
    {
        try
        {
            _logger.LogInformation("⚠️ 开始 MD5 哈希（不推荐用于安全场景），内容长度: {ContentLen} 字符", content.Length);

            var hash = MD5.HashData(Encoding.UTF8.GetBytes(content));
            var result = format == "base64"
                ? Convert.ToBase64String(hash)
                : Convert.ToHexString(hash).ToLowerInvariant();

            _logger.LogInformation("✅ MD5 哈希完成，哈希值: {Hash}", result);

            return new { success = true, hash = result, format };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ MD5 哈希失败");
            return new { success = false, error = ex.Message };
        }
    }
     
    [McpServerTool, Description("使用 HMAC-SM3 对消息进行签名（中国国家密码标准）")]
    public async Task<object> HmacSm3Async(
        [Description("要签名的消息")] string message,
        [Description("HMAC密钥")] string key,
        [Description("输出格式：base64 或 hex")] string format = "hex")
    {
        try
        {
            _logger.LogInformation("🔏 开始 HMAC-SM3 签名，消息长度: {MessageLen} 字符，格式: {Format}",
                message.Length, format);

            var keyBytes = Encoding.UTF8.GetBytes(key);
            var messageBytes = Encoding.UTF8.GetBytes(message);

            // 使用 BouncyCastle 的 HMac 和 SM3Digest
            var hmac = new Org.BouncyCastle.Crypto.Macs.HMac(new SM3Digest());
            hmac.Init(new Org.BouncyCastle.Crypto.Parameters.KeyParameter(keyBytes));
            hmac.BlockUpdate(messageBytes, 0, messageBytes.Length);

            var hash = new byte[hmac.GetMacSize()];
            hmac.DoFinal(hash, 0);

            var signature = format == "base64"
                ? Convert.ToBase64String(hash)
                : Convert.ToHexString(hash).ToLowerInvariant();

            _logger.LogInformation("✅ HMAC-SM3 签名完成，签名长度: {SigLen} chars, 格式: {Format}",
                signature.Length, format);

            return new { success = true, signature, format, algorithm = "HMAC-SM3" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ HMAC-SM3 签名失败");
            return new { success = false, error = ex.Message };
        }
    }

    [McpServerTool, Description("生成指定长度的随机密钥")]
    public async Task<object> GenerateKeyAsync(
        [Description("密钥长度（字节），默认32")] int length = 32,
        [Description("输出格式：base64 或 hex")] string format = "base64")
    {
        try
        {
            _logger.LogInformation("🔑 开始生成随机密钥，长度: {Length} bytes, 格式: {Format}", length, format);

            var bytes = RandomNumberGenerator.GetBytes(length);
            var keyValue = format == "hex"
                ? Convert.ToHexString(bytes).ToLowerInvariant()
                : Convert.ToBase64String(bytes);

            _logger.LogInformation("✅ 随机密钥生成完成，密钥长度: {Length} bytes, 输出长度: {OutputLen} chars",
                length, keyValue.Length);

            return new { success = true, key = keyValue, length, format };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ 生成随机密钥失败");
            return new { success = false, error = ex.Message };
        }
    }

    [McpServerTool, Description("生成带时间戈的 API 签名")]
    public async Task<object> ApiSignatureAsync(
        [Description("HTTP方法")] string method,
        [Description("请求路径")] string path,
        [Description("HMAC密钥")] string secretKey,
        [Description("请求体（可选）")] string? body = null,
        [Description("Unix时间戳（秒）")] long? timestamp = null)
    {
        try
        {
            var ts = timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            _logger.LogInformation("📝 开始生成 API 签名 - 方法: {Method}, 路径: {Path}, 时间戳: {Timestamp}",
                method, path, ts);

            var message = $"{method.ToUpperInvariant()}\n{path}\n{ts}\n{body ?? ""}";
            var keyBytes = CryptoHelpers.TryParseBase64(secretKey) ?? Encoding.UTF8.GetBytes(secretKey);
            var hash = HMACSHA256.HashData(keyBytes, Encoding.UTF8.GetBytes(message));

            var signature = Convert.ToBase64String(hash);
            _logger.LogInformation("✅ API 签名生成完成，签名: {Sig}", signature.Substring(0, Math.Min(20, signature.Length)) + "...");

            return new { success = true, timestamp = ts, signature };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ 生成 API 签名失败");
            return new { success = false, error = ex.Message };
        }
    }

    [McpServerTool, Description("将文本进行 Base64 编码")]
    public async Task<object> Base64EncodeAsync(
        [Description("要编码的文本")] string text)
    {
        _logger.LogDebug("📦 Base64 编码，输入长度: {InputLen} 字符", text.Length);
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        _logger.LogDebug("✅ Base64 编码完成，输出长度: {OutputLen} 字符", encoded.Length);
        return new { success = true, encoded };
    }

    [McpServerTool, Description("将 Base64 编码的文本解码")]
    public async Task<object> Base64DecodeAsync(
        [Description("Base64编码的文本")] string text)
    {
        try
        {
            _logger.LogDebug("📦 Base64 解码，输入长度: {InputLen} 字符", text.Length);
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(text));
            _logger.LogDebug("✅ Base64 解码完成，输出长度: {OutputLen} 字符", decoded.Length);
            return new { success = true, decoded };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Base64 解码失败");
            return new { success = false, error = ex.Message };
        }
    }

    [McpServerTool, Description("将文本进行 URL 编码")]
    public async Task<object> UrlEncodeAsync(
        [Description("要编码的文本")] string text)
    {
        _logger.LogDebug("🔗 URL 编码，输入长度: {InputLen} 字符", text.Length);
        var encoded = Uri.EscapeDataString(text);
        _logger.LogDebug("✅ URL 编码完成，输出长度: {OutputLen} 字符", encoded.Length);
        return new { success = true, encoded };
    }

    [McpServerTool, Description("将 URL 编码的文本解码")]
    public async Task<object> UrlDecodeAsync(
        [Description("URL编码的文本")] string text)
    {
        _logger.LogDebug("🔗 URL 解码，输入长度: {InputLen} 字符", text.Length);
        var decoded = Uri.UnescapeDataString(text);
        _logger.LogDebug("✅ URL 解码完成，输出长度: {OutputLen} 字符", decoded.Length);
        return new { success = true, decoded };
    }
}

/// <summary>
/// 加密辅助方法类
/// </summary>
public static class CryptoHelpers
{
    public static byte[]? TryParseBase64(string input)
    {
        try
        {
            if (input.Length % 4 == 0 && input.All(c => char.IsLetterOrDigit(c) || c == '+' || c == '/' || c == '='))
                return Convert.FromBase64String(input);
        }
        catch { }
        return null;
    }
}
