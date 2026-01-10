using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AIDs.Mcp.Crypto;

/// <summary>
/// 独立运行的 Crypto MCP 服务器
/// 通过 Stdio 与客户端通信，遵循 MCP 协议
/// </summary>
public static class Program
{
    private const string Version = "1.0.0";
    private const string ServerName = "crypto-mcp-server";
    private const int SaltSize = 16;
    private const int IvSize = 16;
    private const int KeySize = 32;
    private const int Pbkdf2Iterations = 100000;
    
    // 日志输出到 stderr，避免干扰 stdio 通信
    private static readonly TextWriter Log = Console.Error;
    
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    private static readonly Dictionary<string, ToolDefinition> Tools = new()
    {
        ["crypto.aes_encrypt"] = new ToolDefinition
        {
            Name = "crypto.aes_encrypt",
            Description = "使用 AES-CBC 模式加密文本，返回 Base64 编码的密文",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["plainText"] = new() { Type = "string", Description = "要加密的明文" },
                    ["key"] = new() { Type = "string", Description = "AES密钥(16/24/32字节)" },
                    ["iv"] = new() { Type = "string", Description = "初始向量IV(16字节)，可选" }
                },
                Required = ["plainText", "key"]
            }
        },
        ["crypto.aes_decrypt"] = new ToolDefinition
        {
            Name = "crypto.aes_decrypt",
            Description = "使用 AES-CBC 模式解密密文",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["cipherText"] = new() { Type = "string", Description = "Base64编码的密文" },
                    ["key"] = new() { Type = "string", Description = "AES密钥" },
                    ["iv"] = new() { Type = "string", Description = "初始向量IV，可选" }
                },
                Required = ["cipherText", "key"]
            }
        },
        ["crypto.hmac_sha256"] = new ToolDefinition
        {
            Name = "crypto.hmac_sha256",
            Description = "使用 HMAC-SHA256 对消息进行签名",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["message"] = new() { Type = "string", Description = "要签名的消息" },
                    ["key"] = new() { Type = "string", Description = "HMAC密钥" },
                    ["format"] = new() { Type = "string", Description = "输出格式：base64 或 hex" }
                },
                Required = ["message", "key"]
            }
        },
        ["crypto.sha256"] = new ToolDefinition
        {
            Name = "crypto.sha256",
            Description = "计算 SHA256 哈希值",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["content"] = new() { Type = "string", Description = "要哈希的内容" },
                    ["format"] = new() { Type = "string", Description = "输出格式：base64 或 hex" }
                },
                Required = ["content"]
            }
        },
        ["crypto.md5"] = new ToolDefinition
        {
            Name = "crypto.md5",
            Description = "计算 MD5 哈希值（仅用于兼容旧系统）",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["content"] = new() { Type = "string", Description = "要哈希的内容" },
                    ["format"] = new() { Type = "string", Description = "输出格式：base64 或 hex" }
                },
                Required = ["content"]
            }
        },
        ["crypto.generate_key"] = new ToolDefinition
        {
            Name = "crypto.generate_key",
            Description = "生成指定长度的随机密钥",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["length"] = new() { Type = "integer", Description = "密钥长度（字节），默认32" },
                    ["format"] = new() { Type = "string", Description = "输出格式：base64 或 hex" }
                },
                Required = []
            }
        },
        ["crypto.api_signature"] = new ToolDefinition
        {
            Name = "crypto.api_signature",
            Description = "生成带时间戳的 API 签名",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["method"] = new() { Type = "string", Description = "HTTP方法" },
                    ["path"] = new() { Type = "string", Description = "请求路径" },
                    ["secretKey"] = new() { Type = "string", Description = "HMAC密钥" },
                    ["body"] = new() { Type = "string", Description = "请求体（可选）" },
                    ["timestamp"] = new() { Type = "integer", Description = "Unix时间戳（秒）" }
                },
                Required = ["method", "path", "secretKey"]
            }
        },
        ["crypto.base64_encode"] = new ToolDefinition
        {
            Name = "crypto.base64_encode",
            Description = "将文本进行 Base64 编码",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["text"] = new() { Type = "string", Description = "要编码的文本" }
                },
                Required = ["text"]
            }
        },
        ["crypto.base64_decode"] = new ToolDefinition
        {
            Name = "crypto.base64_decode",
            Description = "将 Base64 编码的文本解码",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["text"] = new() { Type = "string", Description = "Base64编码的文本" }
                },
                Required = ["text"]
            }
        },
        ["crypto.url_encode"] = new ToolDefinition
        {
            Name = "crypto.url_encode",
            Description = "将文本进行 URL 编码",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["text"] = new() { Type = "string", Description = "要编码的文本" }
                },
                Required = ["text"]
            }
        },
        ["crypto.url_decode"] = new ToolDefinition
        {
            Name = "crypto.url_decode",
            Description = "将 URL 编码的文本解码",
            InputSchema = new JsonSchema
            {
                Type = "object",
                Properties = new Dictionary<string, JsonSchemaProperty>
                {
                    ["text"] = new() { Type = "string", Description = "URL编码的文本" }
                },
                Required = ["text"]
            }
        }
    };

    // 统计信息
    private static int _requestCount;
    private static int _toolCallCount;
    private static readonly DateTime StartTime = DateTime.Now;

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

        // 是否启用详细日志
        var verbose = args.Contains("--verbose") || args.Contains("-V");

        // 启动 MCP 服务器
        await RunServerAsync(verbose);
    }

    private static void ShowHelp()
    {
        Console.WriteLine($"""
            ╔══════════════════════════════════════════════════════════════╗
            ║              Crypto MCP Server v{Version}                       ║
            ║                  加密工具 MCP 服务                            ║
            ╚══════════════════════════════════════════════════════════════╝

            用法: {ServerName} [选项]

            选项:
              -h, --help        显示帮助信息
              -v, --version     显示版本信息
              -l, --list-tools  列出所有可用工具
              -t, --test        运行自测
              -V, --verbose     启用详细日志（输出到 stderr）

            工具列表:
              crypto.aes_encrypt    AES-CBC 加密
              crypto.aes_decrypt    AES-CBC 解密
              crypto.hmac_sha256    HMAC-SHA256 签名
              crypto.sha256         SHA256 哈希
              crypto.md5            MD5 哈希
              crypto.generate_key   生成随机密钥
              crypto.api_signature  生成 API 签名
              crypto.base64_encode  Base64 编码
              crypto.base64_decode  Base64 解码
              crypto.url_encode     URL 编码
              crypto.url_decode     URL 解码

            示例配置 (appsettings.json):
              "McpServices": [
                "Name": "CryptoService",
                "Type": "Stdio",
                "Enabled": true,
                "Stdio": "Command": "{ServerName}"
              ]

            协议: MCP (Model Context Protocol) over Stdio
            通信: JSON-RPC 2.0
            """);
    }

    private static void ListTools()
    {
        Console.WriteLine($"""
            ╔══════════════════════════════════════════════════════════════╗
            ║                    可用工具列表                               ║
            ╚══════════════════════════════════════════════════════════════╝

            """);

        foreach (var (name, tool) in Tools)
        {
            Console.WriteLine($"  📦 {name}");
            Console.WriteLine($"     {tool.Description}");
            Console.WriteLine($"     参数: {string.Join(", ", tool.InputSchema.Properties.Keys)}");
            Console.WriteLine();
        }

        Console.WriteLine($"  共 {Tools.Count} 个工具可用");
    }

    private static void RunSelfTest()
    {
        Console.WriteLine($"""
            ╔══════════════════════════════════════════════════════════════╗
            ║                      自测模式                                 ║
            ╚══════════════════════════════════════════════════════════════╝

            """);

        var passed = 0;
        var failed = 0;

        // 测试 AES 加密/解密
        TestCase("AES 加密/解密", () =>
        {
            var key = "1234567890123456"; // 16 bytes
            var plainText = "Hello, World!";
            var encrypted = AesEncrypt(CreateJsonElement(new { plainText, key }));
            var encryptedObj = (dynamic)encrypted;
            if (!(bool)encryptedObj.success) throw new Exception("加密失败");
            
            var decrypted = AesDecrypt(CreateJsonElement(new { cipherText = (string)encryptedObj.cipherText, key }));
            var decryptedObj = (dynamic)decrypted;
            if (!(bool)decryptedObj.success) throw new Exception("解密失败");
            if ((string)decryptedObj.plainText != plainText) throw new Exception("解密结果不匹配");
        }, ref passed, ref failed);

        // 测试 HMAC-SHA256
        TestCase("HMAC-SHA256 签名", () =>
        {
            var result = HmacSha256(CreateJsonElement(new { message = "test", key = "secret", format = "hex" }));
            var obj = (dynamic)result;
            if (!(bool)obj.success) throw new Exception("签名失败");
            if (string.IsNullOrEmpty((string)obj.signature)) throw new Exception("签名为空");
        }, ref passed, ref failed);

        // 测试 SHA256
        TestCase("SHA256 哈希", () =>
        {
            var result = Sha256(CreateJsonElement(new { content = "test", format = "hex" }));
            var obj = (dynamic)result;
            if (!(bool)obj.success) throw new Exception("哈希失败");
            // SHA256("test") = 9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08
            if (!((string)obj.hash).StartsWith("9f86d081")) throw new Exception("哈希结果不正确");
        }, ref passed, ref failed);

        // 测试 Base64
        TestCase("Base64 编解码", () =>
        {
            var encoded = Base64Encode(CreateJsonElement(new { text = "Hello" }));
            var encodedObj = (dynamic)encoded;
            if ((string)encodedObj.encoded != "SGVsbG8=") throw new Exception("编码结果不正确");
            
            var decoded = Base64Decode(CreateJsonElement(new { text = "SGVsbG8=" }));
            var decodedObj = (dynamic)decoded;
            if ((string)decodedObj.decoded != "Hello") throw new Exception("解码结果不正确");
        }, ref passed, ref failed);

        // 测试密钥生成
        TestCase("随机密钥生成", () =>
        {
            var result = GenerateKey(CreateJsonElement(new { length = 32, format = "base64" }));
            var obj = (dynamic)result;
            if (!(bool)obj.success) throw new Exception("生成失败");
            if (string.IsNullOrEmpty((string)obj.key)) throw new Exception("密钥为空");
        }, ref passed, ref failed);

        Console.WriteLine();
        Console.WriteLine($"  ────────────────────────────────────");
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

    private static JsonElement CreateJsonElement(object obj)
    {
        var json = JsonSerializer.Serialize(obj, JsonOptions);
        return JsonDocument.Parse(json).RootElement;
    }

    private static async Task RunServerAsync(bool verbose)
    {
        // 输出启动日志到 stderr（不干扰 stdio 通信）
        LogInfo("══════════════════════════════════════════════════════════");
        LogInfo($"  🔐 Crypto MCP Server v{Version}");
        LogInfo("══════════════════════════════════════════════════════════");
        LogInfo($"  启动时间:   {StartTime:yyyy-MM-dd HH:mm:ss}");
        LogInfo($"  进程 ID:    {Environment.ProcessId}");
        LogInfo($"  .NET 版本:  {Environment.Version}");
        LogInfo($"  工作目录:   {Environment.CurrentDirectory}");
        LogInfo($"  可用工具:   {Tools.Count} 个");
        LogInfo("──────────────────────────────────────────────────────────");
        LogInfo("  工具列表:");
        foreach (var toolName in Tools.Keys)
        {
            LogInfo($"    • {toolName}");
        }
        LogInfo("──────────────────────────────────────────────────────────");
        LogInfo("  等待客户端连接...");
        LogInfo("");

        using var stdin = Console.OpenStandardInput();
        using var stdout = Console.OpenStandardOutput();
        using var reader = new StreamReader(stdin, Encoding.UTF8);
        using var writer = new StreamWriter(stdout, Encoding.UTF8) { AutoFlush = true };

        while (true)
        {
            var line = await reader.ReadLineAsync();
            if (line == null)
            {
                LogInfo("  客户端断开连接");
                break;
            }

            _requestCount++;

            try
            {
                var request = JsonSerializer.Deserialize<JsonRpcRequest>(line, JsonOptions);
                if (request == null) continue;

                if (verbose)
                {
                    LogDebug($"  ← 收到请求 #{_requestCount}: {request.Method}");
                }

                var response = await HandleRequestAsync(request, verbose);
                var responseJson = JsonSerializer.Serialize(response, JsonOptions);
                
                if (verbose)
                {
                    LogDebug($"  → 发送响应 #{_requestCount}");
                }

                await writer.WriteLineAsync(responseJson);
            }
            catch (Exception ex)
            {
                LogError($"  处理请求失败: {ex.Message}");
                var errorResponse = new JsonRpcResponse
                {
                    Id = null,
                    Error = new JsonRpcError { Code = -32603, Message = ex.Message }
                };
                await writer.WriteLineAsync(JsonSerializer.Serialize(errorResponse, JsonOptions));
            }
        }

        // 输出统计信息
        var uptime = DateTime.Now - StartTime;
        LogInfo("");
        LogInfo("══════════════════════════════════════════════════════════");
        LogInfo("  服务停止");
        LogInfo("──────────────────────────────────────────────────────────");
        LogInfo($"  运行时间:   {uptime.Hours:D2}:{uptime.Minutes:D2}:{uptime.Seconds:D2}");
        LogInfo($"  处理请求:   {_requestCount} 次");
        LogInfo($"  工具调用:   {_toolCallCount} 次");
        LogInfo("══════════════════════════════════════════════════════════");
    }

    private static Task<JsonRpcResponse> HandleRequestAsync(JsonRpcRequest request, bool verbose)
    {
        return request.Method switch
        {
            "initialize" => HandleInitializeAsync(request, verbose),
            "tools/list" => HandleToolsListAsync(request, verbose),
            "tools/call" => HandleToolsCallAsync(request, verbose),
            "ping" => Task.FromResult(CreateResponse(request.Id, new { pong = true })),
            "notifications/initialized" => Task.FromResult(CreateResponse(request.Id, new { })),
            _ => Task.FromResult(CreateErrorResponse(request.Id, -32601, $"Method not found: {request.Method}"))
        };
    }

    private static Task<JsonRpcResponse> HandleInitializeAsync(JsonRpcRequest request, bool verbose)
    {
        LogSuccess("  客户端已连接，初始化完成");
        
        var result = new
        {
            protocolVersion = "2024-11-05",
            capabilities = new
            {
                tools = new { listChanged = false }
            },
            serverInfo = new
            {
                name = ServerName,
                version = Version
            }
        };
        return Task.FromResult(CreateResponse(request.Id, result));
    }

    private static Task<JsonRpcResponse> HandleToolsListAsync(JsonRpcRequest request, bool verbose)
    {
        if (verbose)
        {
            LogDebug($"  列出 {Tools.Count} 个工具");
        }

        var tools = Tools.Values.Select(t => new
        {
            name = t.Name,
            description = t.Description,
            inputSchema = t.InputSchema
        }).ToList();

        return Task.FromResult(CreateResponse(request.Id, new { tools }));
    }

    private static Task<JsonRpcResponse> HandleToolsCallAsync(JsonRpcRequest request, bool verbose)
    {
        try
        {
            var paramsElement = request.Params;
            var toolName = paramsElement.GetProperty("name").GetString() ?? "";
            var arguments = paramsElement.TryGetProperty("arguments", out var argsElement) 
                ? argsElement 
                : default;

            _toolCallCount++;

            if (verbose)
            {
                LogDebug($"  调用工具: {toolName} (第 {_toolCallCount} 次)");
            }

            var result = ExecuteTool(toolName, arguments);
            var content = new[]
            {
                new { type = "text", text = JsonSerializer.Serialize(result, JsonOptions) }
            };

            return Task.FromResult(CreateResponse(request.Id, new { content }));
        }
        catch (Exception ex)
        {
            LogError($"  工具调用失败: {ex.Message}");
            return Task.FromResult(CreateErrorResponse(request.Id, -32000, ex.Message));
        }
    }

    private static object ExecuteTool(string toolName, JsonElement arguments)
    {
        return toolName switch
        {
            "crypto.aes_encrypt" => AesEncrypt(arguments),
            "crypto.aes_decrypt" => AesDecrypt(arguments),
            "crypto.hmac_sha256" => HmacSha256(arguments),
            "crypto.sha256" => Sha256(arguments),
            "crypto.md5" => Md5(arguments),
            "crypto.generate_key" => GenerateKey(arguments),
            "crypto.api_signature" => ApiSignature(arguments),
            "crypto.base64_encode" => Base64Encode(arguments),
            "crypto.base64_decode" => Base64Decode(arguments),
            "crypto.url_encode" => UrlEncode(arguments),
            "crypto.url_decode" => UrlDecode(arguments),
            _ => new { error = $"Unknown tool: {toolName}" }
        };
    }

    #region 日志方法

    private static void LogInfo(string message)
    {
        Log.WriteLine($"[{DateTime.Now:HH:mm:ss}] {message}");
    }

    private static void LogSuccess(string message)
    {
        Log.WriteLine($"[{DateTime.Now:HH:mm:ss}] ✅{message}");
    }

    private static void LogDebug(string message)
    {
        Log.WriteLine($"[{DateTime.Now:HH:mm:ss}] 🔍{message}");
    }

    private static void LogError(string message)
    {
        Log.WriteLine($"[{DateTime.Now:HH:mm:ss}] ❌{message}");
    }

    #endregion

    #region 工具实现

    private static object AesEncrypt(JsonElement args)
    {
        try
        {
            var plainText = args.GetProperty("plainText").GetString() ?? "";
            var key = args.GetProperty("key").GetString() ?? "";
            var iv = args.TryGetProperty("iv", out var ivProp) ? ivProp.GetString() : null;

            var keyBytes = ParseKeyOrIv(key, 16, 32);
            byte[] ivBytes;
            bool prependIv = string.IsNullOrEmpty(iv);

            if (prependIv)
            {
                ivBytes = RandomNumberGenerator.GetBytes(16);
            }
            else
            {
                ivBytes = ParseKeyOrIv(iv!, 16, 16);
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

            return new { success = true, cipherText = result, ivPrepended = prependIv };
        }
        catch (Exception ex)
        {
            return new { success = false, error = ex.Message };
        }
    }

    private static object AesDecrypt(JsonElement args)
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
            return new { success = true, plainText = Encoding.UTF8.GetString(plainBytes) };
        }
        catch (Exception ex)
        {
            return new { success = false, error = ex.Message };
        }
    }

    private static object HmacSha256(JsonElement args)
    {
        try
        {
            var message = args.GetProperty("message").GetString() ?? "";
            var key = args.GetProperty("key").GetString() ?? "";
            var format = args.TryGetProperty("format", out var f) ? f.GetString() ?? "base64" : "base64";

            var keyBytes = TryParseBase64(key) ?? Encoding.UTF8.GetBytes(key);
            var hash = HMACSHA256.HashData(keyBytes, Encoding.UTF8.GetBytes(message));

            var signature = format == "hex" 
                ? Convert.ToHexString(hash).ToLowerInvariant() 
                : Convert.ToBase64String(hash);

            return new { success = true, signature, format };
        }
        catch (Exception ex)
        {
            return new { success = false, error = ex.Message };
        }
    }

    private static object Sha256(JsonElement args)
    {
        try
        {
            var content = args.GetProperty("content").GetString() ?? "";
            var format = args.TryGetProperty("format", out var f) ? f.GetString() ?? "hex" : "hex";

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(content));
            var result = format == "base64" 
                ? Convert.ToBase64String(hash) 
                : Convert.ToHexString(hash).ToLowerInvariant();

            return new { success = true, hash = result, format };
        }
        catch (Exception ex)
        {
            return new { success = false, error = ex.Message };
        }
    }

    private static object Md5(JsonElement args)
    {
        try
        {
            var content = args.GetProperty("content").GetString() ?? "";
            var format = args.TryGetProperty("format", out var f) ? f.GetString() ?? "hex" : "hex";

            var hash = System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(content));
            var result = format == "base64" 
                ? Convert.ToBase64String(hash) 
                : Convert.ToHexString(hash).ToLowerInvariant();

            return new { success = true, hash = result, format };
        }
        catch (Exception ex)
        {
            return new { success = false, error = ex.Message };
        }
    }

    private static object GenerateKey(JsonElement args)
    {
        try
        {
            var length = args.TryGetProperty("length", out var l) ? l.GetInt32() : 32;
            var format = args.TryGetProperty("format", out var f) ? f.GetString() ?? "base64" : "base64";

            var bytes = RandomNumberGenerator.GetBytes(length);
            var key = format == "hex" 
                ? Convert.ToHexString(bytes).ToLowerInvariant() 
                : Convert.ToBase64String(bytes);

            return new { success = true, key, length, format };
        }
        catch (Exception ex)
        {
            return new { success = false, error = ex.Message };
        }
    }

    private static object ApiSignature(JsonElement args)
    {
        try
        {
            var method = args.GetProperty("method").GetString() ?? "GET";
            var path = args.GetProperty("path").GetString() ?? "/";
            var secretKey = args.GetProperty("secretKey").GetString() ?? "";
            var body = args.TryGetProperty("body", out var b) ? b.GetString() : null;
            var timestamp = args.TryGetProperty("timestamp", out var t) 
                ? t.GetInt64() 
                : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            var message = $"{method.ToUpperInvariant()}\n{path}\n{timestamp}\n{body ?? ""}";
            var keyBytes = TryParseBase64(secretKey) ?? Encoding.UTF8.GetBytes(secretKey);
            var hash = HMACSHA256.HashData(keyBytes, Encoding.UTF8.GetBytes(message));

            return new { success = true, timestamp, signature = Convert.ToBase64String(hash) };
        }
        catch (Exception ex)
        {
            return new { success = false, error = ex.Message };
        }
    }

    private static object Base64Encode(JsonElement args)
    {
        var text = args.GetProperty("text").GetString() ?? "";
        return new { success = true, encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(text)) };
    }

    private static object Base64Decode(JsonElement args)
    {
        try
        {
            var text = args.GetProperty("text").GetString() ?? "";
            return new { success = true, decoded = Encoding.UTF8.GetString(Convert.FromBase64String(text)) };
        }
        catch (Exception ex)
        {
            return new { success = false, error = ex.Message };
        }
    }

    private static object UrlEncode(JsonElement args)
    {
        var text = args.GetProperty("text").GetString() ?? "";
        return new { success = true, encoded = Uri.EscapeDataString(text) };
    }

    private static object UrlDecode(JsonElement args)
    {
        var text = args.GetProperty("text").GetString() ?? "";
        return new { success = true, decoded = Uri.UnescapeDataString(text) };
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

        throw new ArgumentException($"Key/IV length must be {minLength}-{maxLength} bytes");
    }

    private static byte[]? TryParseBase64(string input)
    {
        try
        {
            if (input.Length % 4 == 0 && input.All(c => char.IsLetterOrDigit(c) || c == '+' || c == '/' || c == '='))
                return Convert.FromBase64String(input);
        }
        catch { }
        return null;
    }

    private static byte[]? TryParseHex(string input)
    {
        try
        {
            if (input.Length % 2 == 0 && input.All(c => char.IsDigit(c) || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                return Convert.FromHexString(input);
        }
        catch { }
        return null;
    }

    private static JsonRpcResponse CreateResponse(object? id, object result) => new()
    {
        Id = id,
        Result = JsonSerializer.SerializeToElement(result, JsonOptions)
    };

    private static JsonRpcResponse CreateErrorResponse(object? id, int code, string message) => new()
    {
        Id = id,
        Error = new JsonRpcError { Code = code, Message = message }
    };

    #endregion
}

#region MCP 协议模型

public class JsonRpcRequest
{
    [JsonPropertyName("jsonrpc")]
    public string JsonRpc { get; set; } = "2.0";
    
    [JsonPropertyName("id")]
    public object? Id { get; set; }
    
    [JsonPropertyName("method")]
    public string Method { get; set; } = "";
    
    [JsonPropertyName("params")]
    public JsonElement Params { get; set; }
}

public class JsonRpcResponse
{
    [JsonPropertyName("jsonrpc")]
    public string JsonRpc { get; set; } = "2.0";
    
    [JsonPropertyName("id")]
    public object? Id { get; set; }
    
    [JsonPropertyName("result")]
    public JsonElement? Result { get; set; }
    
    [JsonPropertyName("error")]
    public JsonRpcError? Error { get; set; }
}

public class JsonRpcError
{
    [JsonPropertyName("code")]
    public int Code { get; set; }
    
    [JsonPropertyName("message")]
    public string Message { get; set; } = "";
}

public class ToolDefinition
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public JsonSchema InputSchema { get; set; } = new();
}

public class JsonSchema
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "object";
    
    [JsonPropertyName("properties")]
    public Dictionary<string, JsonSchemaProperty> Properties { get; set; } = [];
    
    [JsonPropertyName("required")]
    public string[] Required { get; set; } = [];
}

public class JsonSchemaProperty
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "string";
    
    [JsonPropertyName("description")]
    public string Description { get; set; } = "";
}

#endregion
