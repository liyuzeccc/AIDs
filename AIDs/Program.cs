using AIDs.Mcp;
using AIDs.Plugins;
using AIDs.Plugins.Dynamic;
using AIDs.Testing.Models;
using AIDs.Testing.Plugins;
using AIDs.Testing.Services;
using AIDs.Agents;
using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

// 设置控制台输出编码为 UTF-8
Console.OutputEncoding = System.Text.Encoding.UTF8;

var startTime = Stopwatch.StartNew();

// ============================================================
// 启动 Banner
// ============================================================
Console.WriteLine();
Console.WriteLine("╔══════════════════════════════════════════════════════════════╗");
Console.WriteLine("║                                                              ║");
Console.WriteLine("║     █████╗ ██╗██████╗ ███████╗     █████╗  ██████╗ ████████╗ ║");
Console.WriteLine("║    ██╔══██╗██║██╔══██╗██╔════╝    ██╔══██╗██╔════╝ ╚══██╔══╝ ║");
Console.WriteLine("║    ███████║██║██║  ██║███████╗    ███████║██║  ███╗   ██║    ║");
Console.WriteLine("║    ██╔══██║██║██║  ██║╚════██║    ██╔══██║██║   ██║   ██║    ║");
Console.WriteLine("║    ██║  ██║██║██████╔╝███████║    ██║  ██║╚██████╔╝   ██║    ║");
Console.WriteLine("║    ╚═╝  ╚═╝╚═╝╚═════╝ ╚══════╝    ╚═╝  ╚═╝ ╚═════╝    ╚═╝    ║");
Console.WriteLine("║                                                              ║");
Console.WriteLine("║              API 智能测试代理 v1.0.0                          ║");
Console.WriteLine("║                                                              ║");
Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");
Console.WriteLine();

LogInfo("启动", "正在初始化...");

// ============================================================
// 加载配置
// ============================================================
LogInfo("配置", "加载配置文件...");

var configPath = "appsettings.json";
if (!File.Exists(configPath))
{
    LogWarn("配置", $"配置文件不存在: {configPath}，使用默认配置");
}

var configuration = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile(configPath, optional: true)
    .AddEnvironmentVariables()
    .Build();

var agentConfig = new AgentConfig();
configuration.GetSection("Agent").Bind(agentConfig);

// 解析环境变量
ResolveEnvVariables(agentConfig);

// 模型配置
var mainModelId = agentConfig.MainModel.ModelId;
var mainApiKey = agentConfig.MainModel.ApiKey;
var mainEndpoint = agentConfig.MainModel.Endpoint;

var visionModelId = agentConfig.VisionModel?.ModelId ?? "qwen-vl-plus";
var visionApiKey = agentConfig.VisionModel?.ApiKey ?? "";

LogSuccess("配置", "配置加载完成");
LogInfo("配置", $"工作目录: {Directory.GetCurrentDirectory()}");

// ============================================================
// 初始化 Vision Agent（千问多模态模型）
// ============================================================
VisionAgent? visionAgent = null;
if (agentConfig.VisionModel?.Enabled == true && !string.IsNullOrEmpty(visionApiKey))
{
    LogInfo("Vision", $"初始化 Vision Agent ({visionModelId})...");
    try
    {
        visionAgent = new VisionAgent(visionModelId, visionApiKey);
        LogSuccess("Vision", $"Vision Agent 已就绪 - {visionModelId}");
    }
    catch (Exception ex)
    {
        LogError("Vision", $"Vision Agent 初始化失败: {ex.Message}");
    }
}
else
{
    LogInfo("Vision", "Vision Agent 未启用");
}

// ============================================================
// 创建主 Kernel
// ============================================================
LogInfo("Kernel", $"初始化主模型 ({mainModelId})...");
LogInfo("Kernel", $"API Endpoint: {mainEndpoint}");

var builder = Kernel.CreateBuilder();
builder.AddOpenAIChatCompletion(
    modelId: mainModelId,
    apiKey: mainApiKey,
    endpoint: new Uri(mainEndpoint)
);

var kernel = builder.Build();
LogSuccess("Kernel", $"主模型已就绪 - {mainModelId}");

// ============================================================
// 动态加载插件
// ============================================================
LogInfo("插件", "开始加载插件...");
Console.WriteLine();

var pluginManager = await PluginManager.CreateAsync(kernel, agentConfig);

Console.WriteLine();

// ============================================================
// 加载 API 文档
// ============================================================
var apiDocPlugin = pluginManager.GetPlugin<ApiDocumentPlugin>("ApiDocument");
if (apiDocPlugin != null)
{
    LogInfo("API文档", "尝试加载 API 文档...");
    try
    {
        var apiDocUrl = "http://127.0.0.1:4523/export/openapi/3?version=3.0";
        await apiDocPlugin.LoadApiDocumentFromUrl(apiDocUrl);
        LogSuccess("API文档", $"已加载: {apiDocPlugin.CurrentDocument?.Name} ({apiDocPlugin.CurrentDocument?.Endpoints.Count} 个端点)");
    }
    catch (Exception ex)
    {
        LogWarn("API文档", $"加载失败: {ex.Message}");
    }
}

// 获取测试执行器，尝试传递 MCP Client
IMcpClient? mcpClient = null;
try
{
    // PluginManager 中没有 GetMcpClient 方法
    // 使用 GetPlugin 方法获取已加载的 MCP 服务（如果存在）
    var mcpPlugin = pluginManager.GetPlugin<McpPlugin>("CryptoService");
    if (mcpPlugin != null)
    {
        // 如果需要从 McpPlugin 中提取 client，可以在这里进行
        // 当前 TestExecutorPlugin 不需要 MCP client 参数
    }
}
catch (Exception ex)
{
    LogWarn("MCP", $"无法获取 MCP 客户端: {ex.Message}");
}

var testExecutorPlugin = new TestExecutorPlugin();
var planStorageService = new TestPlanStorageService(AppContext.BaseDirectory);

// ============================================================
// 显示启动摘要
// ============================================================
startTime.Stop();
Console.WriteLine();
Console.WriteLine("┌──────────────────────────────────────────────────────────────┐");
Console.WriteLine("│                        启动摘要                               │");
Console.WriteLine("├──────────────────────────────────────────────────────────────┤");
Console.WriteLine($"│  🤖 主模型:     {mainModelId,-44} │");
if (visionAgent != null)
{
    Console.WriteLine($"│  🖼️  视觉模型:   {visionModelId,-44} │");
}
Console.WriteLine($"│  📦 已加载插件: {pluginManager.LoadedPlugins.Count,-44} │");
Console.WriteLine($"│  ⏱️  启动耗时:   {startTime.ElapsedMilliseconds} ms{new string(' ', 40 - startTime.ElapsedMilliseconds.ToString().Length)} │");
Console.WriteLine($"│  💾 存储目录:   {TruncatePath(planStorageService.StorageDirectory, 44),-44} │");
Console.WriteLine("└──────────────────────────────────────────────────────────────┘");
Console.WriteLine();

// 显示已加载的插件详情
Console.WriteLine("┌──────────────────────────────────────────────────────────────┐");
Console.WriteLine("│                      已加载的插件                             │");
Console.WriteLine("├──────────────────────────────────────────────────────────────┤");
foreach (var info in pluginManager.GetPluginInfos())
{
    var funcs = info.FunctionCount > 0 ? $"{info.FunctionCount} 函数" : "MCP";
    Console.WriteLine($"│  📦 {info.Name,-20} ({funcs,-10}) {info.Type,-15} │");
}
Console.WriteLine("└──────────────────────────────────────────────────────────────┘");
Console.WriteLine();

// ============================================================
// 配置对话服务
// ============================================================
var chat = kernel.GetRequiredService<IChatCompletionService>();
var history = new ChatHistory();

var isApiDocPreloaded = apiDocPlugin?.CurrentDocument != null;

var systemMessage = isApiDocPreloaded
    ? @"
API测试专家。文档已加载。

收到需求后按序执行：
1. GetCurrentDocument()
2. GenerateClarificationQuestions(需求,文档)；若无问题，直接生成计划
3. TestPlanner.GenerateTestPlan(需求,文档,回答)
4. **仅展示生成的测试计划内容，等待用户确认是否保存**

禁止：自动保存测试计划；自动执行测试；调用 SaveTestPlanAsync/ExecuteTestPlan/ConfirmTestPlan。
输出中仅提供测试计划详细内容和说明。用户确认后会通过 save-plan 命令手动保存。
"
    : "API测试专家。先用LoadApiDocumentFromUrl加载文档。";

history.AddSystemMessage(systemMessage);

var agentSettings = new OpenAIPromptExecutionSettings
{
    Temperature = 0.1,
    MaxTokens = 2000,
    ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions,
    StopSequences = ["[执行测试]", "▶️"]
};

// ============================================================
// 显示可用命令
// ============================================================
Console.WriteLine("┌──────────────────────────────────────────────────────────────┐");
Console.WriteLine("│                        可用命令                               │");
Console.WriteLine("├──────────────────────────────────────────────────────────────┤");
Console.WriteLine("│  img <图片路径> [描述]   分析图片并生成测试计划               │");
Console.WriteLine("│  plugins                 列出已加载的插件                     │");
Console.WriteLine("│  add-mcp <名称> <命令>   动态添加 MCP 服务                    │");
Console.WriteLine("│  list-plans              列出已保存的测试计划                 │");
Console.WriteLine("│  save-plan [名称]        保存最近生成的测试计划               │");
Console.WriteLine("│  run-plan <名称>         执行测试计划                         │");
Console.WriteLine("│  clear                   清空对话历史                         │");
Console.WriteLine("│  status                  查看当前状态                         │");
Console.WriteLine("│  help                    显示帮助信息                         │");
Console.WriteLine("│  exit                    退出程序                             │");
Console.WriteLine("└──────────────────────────────────────────────────────────────┘");
Console.WriteLine();

if (isApiDocPreloaded)
{
    LogSuccess("就绪", "API 文档已加载，可以直接描述测试需求");
}
else
{
    LogWarn("就绪", "API 文档未加载，请先提供 API 文档 URL");
}
Console.WriteLine();

// ============================================================
// 辅助函数
// ============================================================
JsonSerializerOptions JsonSerializerOption = new()
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
};

async Task ExecuteSavedPlanAsync(string identifier)
{
    try
    {
        LogInfo("执行", $"加载测试文件: {identifier}");
        var planJson = await planStorageService.LoadPlanJsonAsync(identifier);
        var plan = JsonSerializer.Deserialize<TestPlan>(planJson, JsonSerializerOption);
        if (plan == null)
        {
            LogError("执行", "无法解析测试计划文件");
            return;
        }

        plan.Status = TestPlanStatus.Confirmed;
        var normalizedJson = JsonSerializer.Serialize(plan);

        LogInfo("执行", "正在执行测试计划...");
        Console.WriteLine();
        var report = await testExecutorPlugin.ExecuteTestPlan(normalizedJson);
        Console.WriteLine(report);
    }
    catch (Exception ex)
    {
        LogError("执行", $"无法执行测试计划: {ex.Message}");
    }
}

void ShowHelp()
{
    Console.WriteLine();
    Console.WriteLine("┌──────────────────────────────────────────────────────────────┐");
    Console.WriteLine("│                        帮助信息                               │");
    Console.WriteLine("├──────────────────────────────────────────────────────────────┤");
    Console.WriteLine("│                                                              │");
    Console.WriteLine("│  💬 对话命令:                                                 │");
    Console.WriteLine("│     直接输入测试需求，如：\"测试登录功能\"                      │");
    Console.WriteLine("│                                                              │");
    Console.WriteLine("│  🖼️  图片分析:                                                │");
    Console.WriteLine("│     img <路径>           分析图片内容                         │");
    Console.WriteLine("│     img <路径> <描述>    带提示词分析图片                     │");
    Console.WriteLine("│                                                              │");
    Console.WriteLine("│  📦 插件管理:                                                 │");
    Console.WriteLine("│     plugins              查看已加载插件                       │");
    Console.WriteLine("│     add-mcp <名> <命令>  动态添加 MCP 服务                    │");
    Console.WriteLine("│                                                              │");
    Console.WriteLine("│  📋 测试计划:                                                 │");
    Console.WriteLine("│     save-plan [名称]     保存最近生成的测试计划               │");
    Console.WriteLine("│     list-plans           列出所有测试计划                     │");
    Console.WriteLine("│     run-plan <名称>      执行指定计划                         │");
    Console.WriteLine("│                                                              │");
    Console.WriteLine("│  ⚙️  系统命令:                                                │");
    Console.WriteLine("│     status               查看系统状态                         │");
    Console.WriteLine("│     clear                清空对话历史                         │");
    Console.WriteLine("│     exit                 退出程序                             │");
    Console.WriteLine("│                                                              │");
    Console.WriteLine("│  ⌨️  快捷键:                                                  │");
    Console.WriteLine("│     Ctrl+C               中断当前回复                         │");
    Console.WriteLine("│                                                              │");
    Console.WriteLine("└──────────────────────────────────────────────────────────────┘");
    Console.WriteLine();
}

// 命令行参数处理
if (args.Length >= 2 && string.Equals(args[0], "run-plan", StringComparison.OrdinalIgnoreCase))
{
    await ExecuteSavedPlanAsync(args[1]);
    await pluginManager.DisposeAsync();
    return;
}

// ============================================================
// 主循环
// ============================================================
const int MAX_HISTORY_MESSAGES = 6;
int messageCount = 0;
string? lastGeneratedPlanJson = null;  // 跟踪最近生成的测试计划

while (true)
{
    Console.Write("用户> ");
    var userInput = Console.ReadLine();

    if (string.IsNullOrWhiteSpace(userInput)) continue;

    if (string.Equals(userInput, "exit", StringComparison.OrdinalIgnoreCase)) break;

    // help 命令
    if (string.Equals(userInput, "help", StringComparison.OrdinalIgnoreCase))
    {
        ShowHelp();
        continue;
    }

    // plugins 命令 - 列出已加载的插件
    if (string.Equals(userInput, "plugins", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine();
        Console.WriteLine("📦 已加载的插件：");
        Console.WriteLine("─────────────────────────────────────");
        foreach (var info in pluginManager.GetPluginInfos())
        {
            Console.WriteLine($"  • {info.Name} ({info.Type})");
            if (info.Functions.Count > 0)
            {
                var funcsDisplay = string.Join(", ", info.Functions.Take(5));
                if (info.Functions.Count > 5) funcsDisplay += "...";
                Console.WriteLine($"    函数: {funcsDisplay}");
            }
        }
        Console.WriteLine();
        continue;
    }

    // add-mcp 命令 - 动态添加 MCP 服务
    if (userInput.StartsWith("add-mcp ", StringComparison.OrdinalIgnoreCase))
    {
        var parts = userInput[8..].Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            Console.WriteLine();
            LogInfo("用法", "add-mcp <服务名称> <命令>");
            LogInfo("示例", "add-mcp Puppeteer npx -y @anthropic/mcp-server-puppeteer");
            Console.WriteLine();
            continue;
        }

        var serviceName = parts[0];
        var command = parts[1];
        var cmdParts = command.Split(' ', 2);

        var mcpConfig = new McpServiceConfig
        {
            Name = serviceName,
            Type = McpServiceType.Stdio,
            Enabled = true,
            Stdio = new StdioConfig
            {
                Command = cmdParts[0],
                Arguments = cmdParts.Length > 1 ? cmdParts[1] : "",
                TimeoutSeconds = 30
            }
        };

        LogInfo("MCP", $"正在加载服务: {serviceName}...");
        var success = await pluginManager.AddMcpServiceAsync(mcpConfig);
        if (success)
        {
            LogSuccess("MCP", $"服务 '{serviceName}' 已成功加载");
        }
        else
        {
            LogError("MCP", $"服务 '{serviceName}' 加载失败");
        }
        Console.WriteLine();
        continue;
    }

    // clear 命令
    if (string.Equals(userInput, "clear", StringComparison.OrdinalIgnoreCase))
    {
        var systemMsg = history.FirstOrDefault(m => m.Role == AuthorRole.System);
        history.Clear();
        if (systemMsg != null) history.Add(systemMsg);
        messageCount = 0;
        LogSuccess("系统", "对话历史已清空");
        Console.WriteLine();
        continue;
    }

    // status 命令
    if (string.Equals(userInput, "status", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine();
        Console.WriteLine("📊 系统状态：");
        Console.WriteLine("─────────────────────────────────────");
        Console.WriteLine($"  主模型:       {mainModelId}");
        if (visionAgent != null) 
            Console.WriteLine($"  视觉模型:     {visionModelId}");
        Console.WriteLine($"  已加载插件:   {pluginManager.LoadedPlugins.Count}");
        Console.WriteLine($"  对话轮数:     {messageCount}");
        Console.WriteLine($"  历史消息数:   {history.Count}");
        Console.WriteLine($"  API文档状态:  {(isApiDocPreloaded ? "已加载" : "未加载")}");
        Console.WriteLine();
        continue;
    }

    // list-plans 命令
    if (string.Equals(userInput, "list-plans", StringComparison.OrdinalIgnoreCase))
    {
        var plans = planStorageService.ListPlans().ToList();
        Console.WriteLine();
        if (plans.Count == 0)
        {
            LogInfo("计划", "尚未保存任何测试计划");
        }
        else
        {
            Console.WriteLine("📋 已保存的测试计划：");
            Console.WriteLine("─────────────────────────────────────");
            foreach (var planName in plans)
            {
                Console.WriteLine($"  • {planName}");
            }
        }
        Console.WriteLine();
        continue;
    }

    // run-plan 命令
    if (userInput.StartsWith("run-plan", StringComparison.OrdinalIgnoreCase))
    {
        var parts = userInput.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            LogInfo("用法", "run-plan <计划名称或路径>");
            Console.WriteLine();
            continue;
        }
        await ExecuteSavedPlanAsync(parts[1]);
        continue;
    }

    // save-plan 命令 - 保存最近生成的测试计划
    if (userInput.StartsWith("save-plan", StringComparison.OrdinalIgnoreCase))
    {
        if (string.IsNullOrEmpty(lastGeneratedPlanJson))
        {
            LogWarn("保存", "没有可保存的测试计划，请先生成测试计划");
            Console.WriteLine();
            continue;
        }

        var parts = userInput.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var planName = parts.Length > 1 ? parts[1] : null;

        try
        {
            LogInfo("保存", "正在保存测试计划...");
            var filePath = await planStorageService.SavePlanJsonAsync(lastGeneratedPlanJson, planName);
            LogSuccess("保存", $"测试计划已保存至: {filePath}");
            
            // 生成运行脚本
            var scripts = planStorageService.GenerateRunnerScripts(filePath);
            LogInfo("脚本", $"已生成运行脚本:");
            Console.WriteLine($"  • Windows: {scripts.cmdPath}");
            Console.WriteLine($"  • Linux/Mac: {scripts.shPath}");
            
            // 清空已保存的计划
            lastGeneratedPlanJson = null;
        }
        catch (Exception ex)
        {
            LogError("保存", $"保存失败: {ex.Message}");
        }
        Console.WriteLine();
        continue;
    }

    // img 命令 - 图片分析
    if (userInput.StartsWith("img ", StringComparison.OrdinalIgnoreCase))
    {
        if (visionAgent == null)
        {
            LogError("Vision", "Vision Agent 未启用，请在配置文件中启用 VisionModel");
            Console.WriteLine();
            continue;
        }

        var rest = userInput[4..].Trim();
        if (string.IsNullOrWhiteSpace(rest))
        {
            LogInfo("用法", "img <图片路径> [描述]");
            Console.WriteLine();
            continue;
        }

        var parts = rest.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var imgPath = parts[0];

        try
        {
            Console.WriteLine();
            LogInfo("Vision", "正在分析图片...");
            var sw = Stopwatch.StartNew();
            var imageDescription = await visionAgent.ExtractTestRequirementAsync(imgPath);
            sw.Stop();

            Console.WriteLine();
            Console.WriteLine("┌──────────────────────────────────────────────────────────────┐");
            Console.WriteLine("│                      📷 图片分析结果                          │");
            Console.WriteLine("├──────────────────────────────────────────────────────────────┤");
            Console.WriteLine(imageDescription);
            Console.WriteLine("└──────────────────────────────────────────────────────────────┘");
            LogInfo("Vision", $"分析耗时: {sw.ElapsedMilliseconds} ms");
            Console.WriteLine();

            Console.Write("是否将分析结果发送给主 Agent 生成测试计划？(y/n): ");
            var confirm = Console.ReadLine()?.Trim().ToLowerInvariant();

            if (confirm is "y" or "yes" or "是")
            {
                Console.WriteLine();
                LogInfo("Agent", "正在生成测试计划...");
                Console.WriteLine();
                
                var contextMessage = $"[图片分析结果]\n{imageDescription}\n\n请根据以上内容生成 API 测试计划。";
                history.AddUserMessage(contextMessage);
                messageCount++;

                Console.Write("助手> ");
                var full = new System.Text.StringBuilder();

                await foreach (var chunk in chat.GetStreamingChatMessageContentsAsync(
                    chatHistory: history,
                    executionSettings: agentSettings,
                    kernel: kernel,
                    cancellationToken: CancellationToken.None))
                {
                    if (!string.IsNullOrEmpty(chunk.Content))
                    {
                        Console.Write(chunk.Content);
                        full.Append(chunk.Content);
                    }
                }

                Console.WriteLine("\n");
                history.AddAssistantMessage(full.ToString());

                // 保存最近生成的测试计划
                lastGeneratedPlanJson = full.ToString();
            }
            else
            {
                LogInfo("Vision", "已取消，分析结果未发送");
                Console.WriteLine();
            }
        }
        catch (Exception ex)
        {
            LogError("Vision", $"图片处理失败: {ex.Message}");
            Console.WriteLine();
        }
        continue;
    }

    // 检查对话历史长度
    if (messageCount > MAX_HISTORY_MESSAGES)
    {
        Console.WriteLine();
        LogWarn("系统", "对话历史过长，正在清理...");
        var systemMsg = history.FirstOrDefault(m => m.Role == AuthorRole.System);
        var recentMessages = history.Skip(history.Count - 4).ToList();
        history.Clear();
        if (systemMsg != null) history.Add(systemMsg);
        foreach (var msg in recentMessages) history.Add(msg);
        messageCount = recentMessages.Count / 2;
        LogInfo("系统", $"已清理，保留 {messageCount} 轮对话");
        Console.WriteLine();
    }

    // 普通对话
    history.AddUserMessage(userInput);
    messageCount++;

    Console.Write("助手> ");
    var fullResponse = new System.Text.StringBuilder();

    using var cts = new CancellationTokenSource();
    ConsoleCancelEventHandler cancelHandler = (_, e) =>
    {
        cts.Cancel();
        e.Cancel = true;
        Console.WriteLine();
        LogInfo("系统", "已中断当前回复");
        Console.WriteLine();
    };
    Console.CancelKeyPress += cancelHandler;

    try
    {
        await foreach (var chunk in chat.GetStreamingChatMessageContentsAsync(
                           chatHistory: history,
                           executionSettings: agentSettings,
                           kernel: kernel,
                           cancellationToken: cts.Token))
        {
            if (!string.IsNullOrEmpty(chunk.Content))
            {
                Console.Write(chunk.Content);
                fullResponse.Append(chunk.Content);
            }
            if (cts.IsCancellationRequested) break;
        }
    }
    catch (OperationCanceledException) { }
    catch (Exception ex) when (ex.Message.Contains("maximum context length"))
    {
        Console.WriteLine();
        LogError("系统", "对话历史超过模型限制，正在清理...");
        var systemMsg = history.FirstOrDefault(m => m.Role == AuthorRole.System);
        history.Clear();
        if (systemMsg != null) history.Add(systemMsg);
        messageCount = 0;
        LogInfo("系统", "请重新描述需求");
        Console.WriteLine();
        continue;
    }
    finally
    {
        Console.CancelKeyPress -= cancelHandler;
    }

    Console.WriteLine("\n");
    var responseText = fullResponse.ToString();
    history.AddAssistantMessage(responseText);
    
    // 尝试从响应中提取测试计划 JSON
    TryExtractTestPlan(responseText, ref lastGeneratedPlanJson);
}

// 清理资源
Console.WriteLine();
LogInfo("系统", "正在清理资源...");
await pluginManager.DisposeAsync();
LogSuccess("系统", "资源清理完成");
Console.WriteLine();
Console.WriteLine("👋 感谢使用 AIds Agent，再见！");
Console.WriteLine();

// ============================================================
// 辅助方法
// ============================================================
static void ResolveEnvVariables(AgentConfig config)
{
    config.MainModel.ApiKey = ResolveEnv(config.MainModel.ApiKey);
    if (config.VisionModel != null)
    {
        config.VisionModel.ApiKey = ResolveEnv(config.VisionModel.ApiKey);
    }
}

static string ResolveEnv(string input)
{
    if (string.IsNullOrEmpty(input)) return input;
    
    return Regex.Replace(input, @"\$\{([^}]+)\}", match =>
    {
        var varName = match.Groups[1].Value;
        return Environment.GetEnvironmentVariable(varName) ?? match.Value;
    });
}

static void LogInfo(string tag, string message)
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ℹ️  [{tag}] {message}");
}

static void LogSuccess(string tag, string message)
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ✅ [{tag}] {message}");
}

static void LogWarn(string tag, string message)
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ⚠️  [{tag}] {message}");
}

static void LogError(string tag, string message)
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ❌ [{tag}] {message}");
}

static string TruncatePath(string path, int maxLength)
{
    if (path.Length <= maxLength) return path;
    return "..." + path[^(maxLength - 3)..];
}

static void TryExtractTestPlan(string responseText, ref string? lastGeneratedPlanJson)
{
    try
    {
        // 尝试从响应提取 JSON（支持 markdown 代码块）
        var jsonStart = responseText.IndexOf('{');
        var jsonEnd = responseText.LastIndexOf('}');
        
        if (jsonStart >= 0 && jsonEnd > jsonStart)
        {
            var potentialJson = responseText.Substring(jsonStart, jsonEnd - jsonStart + 1);
            
            // 验证是否为有效的测试计划 JSON
            var testPlan = JsonSerializer.Deserialize<TestPlan>(potentialJson);
            if (testPlan?.Steps != null && testPlan.Steps.Count > 0)
            {
                lastGeneratedPlanJson = potentialJson;
                Console.WriteLine();
                LogSuccess("提示", "检测到测试计划，如需保存请输入: save-plan [计划名称]");
                Console.WriteLine();
            }
        }
    }
    catch
    {
        // 无法提取或验证失败，忽略
    }
}