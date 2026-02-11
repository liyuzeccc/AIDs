using AIDs.Shared.Configuration;
using AIDs.Shared.Plugins.Dynamic;
using AIDs.Shared.Shared.Agents;
using AIDs.Shared.Shared.Configuration;
using AIDs.Shared.Shared.Models;
using AIDs.Shared.Shared.Utilities;
using AIDs.Shared.Testing.Plugins;
using AIDs.Shared.Testing.Services;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Milvus.Client;
using OpenAI;
using System.ClientModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

// 设置控制台输出编码为 UTF-8
Console.OutputEncoding = System.Text.Encoding.UTF8;

// ============================================================
// 初始化控制台日志记录器
// ============================================================
var consoleLogger = new AIDs.Shared.Utilities.ConsoleLogger(Console.Out);
Console.SetOut(consoleLogger);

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

ProgramUtilities.LogInfo("启动", "正在初始化...");

// ============================================================
// 加载配置
// ============================================================
ProgramUtilities.LogInfo("配置", "加载配置文件...");

var configPath = "appsettings.json";
if (!File.Exists(configPath))
{
    ProgramUtilities.LogWarn("配置", $"配置文件不存在: {configPath}，使用默认配置");
}

var configuration = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile(configPath, optional: true)
    .AddEnvironmentVariables()
    .Build();

var agentConfig = new AgentConfig();
configuration.GetSection("Agent").Bind(agentConfig);

// 解析环境变量
ProgramUtilities.ResolveEnvVariables(agentConfig);

// 模型配置
var mainModelId = agentConfig.MainModel.ModelId;
var mainApiKey = agentConfig.MainModel.ApiKey;
var mainEndpoint = agentConfig.MainModel.Endpoint;

var visionModelId = agentConfig.VisionModel?.ModelId ?? "qwen-vl-plus";
var visionApiKey = agentConfig.VisionModel?.ApiKey ?? "";

var embeddingModelId = agentConfig.EmbeddingModel?.ModelId ?? "";
var embeddingApiKey = agentConfig.EmbeddingModel?.ApiKey ?? "";
var embeddingEndpoint = agentConfig.EmbeddingModel?.Endpoint ?? "";
var embeddingEnabled = agentConfig.EmbeddingModel?.Enabled == true;

ProgramUtilities.LogSuccess("配置", "配置加载完成");
ProgramUtilities.LogInfo("配置", $"工作目录: {Directory.GetCurrentDirectory()}");

// ============================================================
// 初始化 Vision Agent（千问多模态模型）
// ============================================================
VisionAgent? visionAgent = null;
if (agentConfig.VisionModel?.Enabled == true && !string.IsNullOrEmpty(visionApiKey))
{
    ProgramUtilities.LogInfo("Vision", $"初始化 Vision Agent ({visionModelId})...");
    try
    {
        visionAgent = new VisionAgent(visionModelId, visionApiKey);
        ProgramUtilities.LogSuccess("Vision", $"Vision Agent 已就绪 - {visionModelId}");
    }
    catch (Exception ex)
    {
        ProgramUtilities.LogError("Vision", $"Vision Agent 初始化失败: {ex.Message}");
    }
}
else
{
    ProgramUtilities.LogInfo("Vision", "Vision Agent 未启用");
}

// ============================================================
// 创建主 Kernel
// ============================================================
ProgramUtilities.LogInfo("Kernel", $"初始化主模型 ({mainModelId})...");
ProgramUtilities.LogInfo("Kernel", $"API Endpoint: {mainEndpoint}");

var builder = Kernel.CreateBuilder();
builder.AddOpenAIChatCompletion(
    modelId: mainModelId,
    apiKey: mainApiKey,
    endpoint: new Uri(mainEndpoint)
);

if (embeddingEnabled && !string.IsNullOrWhiteSpace(embeddingModelId) && !string.IsNullOrWhiteSpace(embeddingEndpoint))
{
    var embeddingClientOptions = new OpenAIClientOptions
    {
        Endpoint = new Uri(embeddingEndpoint)
    };
    var embeddingClient = new OpenAIClient(
        new ApiKeyCredential(string.IsNullOrWhiteSpace(embeddingApiKey) ? "ollama" : embeddingApiKey),
        embeddingClientOptions);
    var embeddingGenerator = embeddingClient.GetEmbeddingClient(embeddingModelId);
    Func<string, Task<ReadOnlyMemory<float>>> embeddingFunc = async text =>
    {
        var embedding = await embeddingGenerator.GenerateEmbeddingAsync(text);
        return embedding.Value.ToFloats();
    };

    builder.Services.AddSingleton(embeddingFunc);
}

var kernel = builder.Build();
ProgramUtilities.LogSuccess("Kernel", $"主模型已就绪 - {mainModelId}");

// ============================================================
// 动态加载插件
// ============================================================
ProgramUtilities.LogInfo("插件", "开始加载插件...");
Console.WriteLine();

var pluginManager = await PluginManager.CreateAsync(kernel, agentConfig);

if (pluginManager.SkillManager != null && embeddingEnabled && !string.IsNullOrWhiteSpace(embeddingModelId))
{
    var milvusConfig = agentConfig.Milvus;
    if (milvusConfig?.Enabled == true && !string.IsNullOrWhiteSpace(milvusConfig.Endpoint) && milvusConfig.VectorDimension > 0)
    {
        var scheme = milvusConfig.UseSsl ? "https" : "http";
        var endpointUri = new Uri($"{scheme}://{milvusConfig.Endpoint}:{milvusConfig.Port}");
        var milvusClient = new MilvusClient(
            endpointUri,
            milvusConfig.Username ?? string.Empty,
            milvusConfig.Password ?? string.Empty,
            milvusConfig.Database,
            default(CallOptions),
            loggerFactory: null);

        var matcher = pluginManager.SkillManager.CreateMilvusMatcher(
            milvusClient,
            milvusConfig.SkillCollection,
            milvusConfig.VectorDimension);

        var embeddingFunc = kernel.GetRequiredService<Func<string, Task<ReadOnlyMemory<float>>>>();
        pluginManager.SkillManager.SetMilvusMatcher(matcher, embeddingFunc);

        await matcher.IndexSkillsAsync(embeddingFunc);
        ProgramUtilities.LogSuccess("Skill", $"Milvus 向量索引已完成: {milvusConfig.SkillCollection}");
    }
    else if (milvusConfig?.Enabled == true)
    {
        ProgramUtilities.LogWarn("Skill", "Milvus 已启用但配置不完整，跳过向量索引");
    }
}

Console.WriteLine();

// ============================================================
// 加载 API 文档（支持 Skill 和 URL 两种方式）
// ============================================================
var apiDocPlugin = pluginManager.GetPlugin<ApiDocumentPlugin>("ApiDocument");
var hasApiSkill = false;
var apiSkillNames = new List<string>();

// 检查是否有 API 相关的 Skill
if (pluginManager.SkillManager != null)
{
    var skills = pluginManager.SkillManager.GetAllSkills();
    foreach (var (name, skill) in skills)
    {
        var desc = skill.Description.ToLowerInvariant();
        if (desc.Contains("api") || desc.Contains("接口") || desc.Contains("云电脑") || desc.Contains("管理"))
        {
            hasApiSkill = true;
            apiSkillNames.Add(name);
            ProgramUtilities.LogInfo("Skill", $"发现 API Skill: {name}");
        }
    }
}

// 如果没有 API Skill，尝试从 URL 加载
if (!hasApiSkill && apiDocPlugin != null)
{
    ProgramUtilities.LogInfo("API文档", "尝试加载 API 文档...");
    try
    {
        var apiDocUrl = "http://127.0.0.1:4523/export/openapi/3?version=3.0";
        await apiDocPlugin.LoadApiDocumentFromUrl(apiDocUrl);
        ProgramUtilities.LogSuccess("API文档", $"已加载: {apiDocPlugin.CurrentDocument?.Name} ({apiDocPlugin.CurrentDocument?.Endpoints.Count} 个端点)");
    }
    catch (Exception ex)
    {
        ProgramUtilities.LogWarn("API文档", $"加载失败: {ex.Message}");
    }
}
else if (hasApiSkill)
{
    ProgramUtilities.LogSuccess("API文档", $"将通过 Skill 按需加载 ({string.Join(", ", apiSkillNames)})");
}

// 创建测试执行器，注入 MCP 客户端解析器和配置
var testExecutorPlugin = new TestExecutorPlugin(pluginManager, kernel, configuration);
var planStorageService = new TestPlanStorageService(AppContext.BaseDirectory);

// 显示已加载的 MCP 服务
var mcpServices = pluginManager.GetRegisteredServiceNames();
if (mcpServices.Count > 0)
{
    ProgramUtilities.LogInfo("MCP", $"可用 MCP 服务: {string.Join(", ", mcpServices)}");
}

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
Console.WriteLine($"│  💾 存储目录:   {ProgramUtilities.TruncatePath(planStorageService.StorageDirectory, 44),-44} │");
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

// 根据API文档加载方式选择不同的system message
string systemMessage;
if (isApiDocPreloaded)
{
    systemMessage = AgentPrompts.ApiDocumentPreloadedPrompt;
}
else if (hasApiSkill)
{
    var skillList = string.Join(", ", apiSkillNames);
    systemMessage = AgentPrompts.GetApiSkillsPrompt(skillList);
}
else
{
    systemMessage = AgentPrompts.DefaultPrompt;
}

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
Console.WriteLine("│  img <图片路径> [描述]   提取图片文本并分析需求               │");
Console.WriteLine("│  plugins                 列出已加载的插件                     │");
Console.WriteLine("│  add-mcp <名称> <命令>   动态添加 MCP 服务                    │");
Console.WriteLine("│  list-plans              列出已保存的测试计划                 │");
Console.WriteLine("│  save-plan [名称]        保存最近生成的测试计划               │");
Console.WriteLine("│  run-plan <名称>         执行测试计划                         │");
Console.WriteLine("│  savelog [名称]          保存控制台输出到日志文件             │");
Console.WriteLine("│  clear                   清空对话历史                         │");
Console.WriteLine("│  status                  查看当前状态                         │");
Console.WriteLine("│  help                    显示帮助信息                         │");
Console.WriteLine("│  exit                    退出程序                             │");
Console.WriteLine("└──────────────────────────────────────────────────────────────┘");
Console.WriteLine();

if (isApiDocPreloaded)
{
    ProgramUtilities.LogSuccess("就绪", "API 文档已加载，可以直接描述测试需求");
}
else if (hasApiSkill)
{
    ProgramUtilities.LogSuccess("就绪", $"API Skills 已就绪 ({string.Join(", ", apiSkillNames)})，Agent 将按需加载文档");
}
else
{
    ProgramUtilities.LogWarn("就绪", "API 文档未加载，请先提供 API 文档 URL 或配置 Skill");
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

// 命令行参数处理
if (args.Length >= 2 && string.Equals(args[0], "run-plan", StringComparison.OrdinalIgnoreCase))
{
    await PlanExecution.ExecuteSavedPlanAsync(args[1], planStorageService, testExecutorPlugin, JsonSerializerOption);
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
        PlanExecution.ShowHelp();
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
            ProgramUtilities.LogInfo("用法", "add-mcp <服务名称> <命令>");
            ProgramUtilities.LogInfo("示例", "add-mcp Puppeteer npx -y @anthropic/mcp-server-puppeteer");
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

        ProgramUtilities.LogInfo("MCP", $"正在加载服务: {serviceName}...");
        var success = await pluginManager.AddMcpServiceAsync(mcpConfig);
        if (success)
        {
            ProgramUtilities.LogSuccess("MCP", $"服务 '{serviceName}' 已成功加载");
        }
        else
        {
            ProgramUtilities.LogError("MCP", $"服务 '{serviceName}' 加载失败");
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
        ProgramUtilities.LogSuccess("系统", "对话历史已清空");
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
            ProgramUtilities.LogInfo("计划", "尚未保存任何测试计划");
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
            ProgramUtilities.LogInfo("用法", "run-plan <计划名称或路径>");
            Console.WriteLine();
            continue;
        }
        await PlanExecution.ExecuteSavedPlanAsync(parts[1], planStorageService, testExecutorPlugin, JsonSerializerOption);
        continue;
    }

    // save-plan 命令 - 保存最近生成的测试计划
    if (userInput.StartsWith("save-plan", StringComparison.OrdinalIgnoreCase))
    {
        if (string.IsNullOrEmpty(lastGeneratedPlanJson))
        {
            ProgramUtilities.LogWarn("保存", "没有可保存的测试计划，请先生成测试计划");
            Console.WriteLine();
            continue;
        }

        var parts = userInput.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var planName = parts.Length > 1 ? parts[1] : null;

        try
        {
            ProgramUtilities.LogInfo("保存", "正在保存测试计划...");
            var filePath = await planStorageService.SavePlanJsonAsync(lastGeneratedPlanJson, planName);
            ProgramUtilities.LogSuccess("保存", $"测试计划已保存至: {filePath}");
        }
        catch (Exception ex)
        {
            ProgramUtilities.LogError("保存", $"保存失败: {ex.Message}");
        }
        Console.WriteLine();
        continue;
    }

    // savelog 命令 - 保存控制台输出到日志文件
    if (userInput.StartsWith("savelog", StringComparison.OrdinalIgnoreCase))
    {
        var parts = userInput.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var logFileName = parts.Length > 1 ? parts[1] : null;

        try
        {
            ProgramUtilities.LogInfo("日志", "正在保存控制台输出...");
            var logFilePath = await consoleLogger.SaveToFileAsync(logFileName);
            ProgramUtilities.LogSuccess("日志", $"控制台输出已保存至: {logFilePath}");
            ProgramUtilities.LogInfo("日志", $"日志大小: {consoleLogger.BufferSize:N0} 字符");
        }
        catch (Exception ex)
        {
            ProgramUtilities.LogError("日志", $"保存失败: {ex.Message}");
        }
        Console.WriteLine();
        continue;
    }

    // img 命令 - 图片分析
    if (userInput.StartsWith("img ", StringComparison.OrdinalIgnoreCase))
    {
        if (visionAgent == null)
        {
            ProgramUtilities.LogError("Vision", "Vision Agent 未启用，请在配置文件中启用 VisionModel");
            Console.WriteLine();
            continue;
        }

        var rest = userInput[4..].Trim();
        if (string.IsNullOrWhiteSpace(rest))
        {
            ProgramUtilities.LogInfo("用法", "img <图片路径> [描述]");
            Console.WriteLine();
            continue;
        }

        var parts = rest.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var imgPath = parts[0];

        try
        {
            Console.WriteLine();
            ProgramUtilities.LogInfo("Vision", "正在提取图片文本...");
            var sw = Stopwatch.StartNew();
            var imageDescription = await visionAgent.ExtractTestRequirementAsync(imgPath);
            sw.Stop();

            Console.WriteLine();
            Console.WriteLine("┌──────────────────────────────────────────────────────────────┐");
            Console.WriteLine("│                      📷 图片文本提取结果                      │");
            Console.WriteLine("├──────────────────────────────────────────────────────────────┤");
            Console.WriteLine(imageDescription);
            Console.WriteLine("└──────────────────────────────────────────────────────────────┘");
            ProgramUtilities.LogInfo("Vision", $"提取耗时: {sw.ElapsedMilliseconds} ms");
            Console.WriteLine();

            Console.Write("是否将提取的文本发送给主 Agent 进行需求分析？(y/n): ");
            var confirm = Console.ReadLine()?.Trim().ToLowerInvariant();

            if (confirm is "y" or "yes" or "是")
            {
                Console.WriteLine();
                ProgramUtilities.LogInfo("Agent", "正在分析需求...");
                Console.WriteLine();
                
                var contextMessage = $"[图片提取的文本内容]\n{imageDescription}\n\n请先分析这些文本内容，理解用户的测试需求。不要立即生成测试计划，先与我确认需求理解是否正确。";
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

                // 注意：此时不提取测试计划，因为是分析阶段
                // lastGeneratedPlanJson 暂不设置，等用户确认后再生成计划
            }
            else
            {
                ProgramUtilities.LogInfo("Vision", "已取消，文本内容未发送");
                Console.WriteLine();
            }
        }
        catch (Exception ex)
        {
            ProgramUtilities.LogError("Vision", $"图片处理失败: {ex.Message}");
            Console.WriteLine();
        }
        continue;
    }

    // 检查对话历史长度
    if (messageCount > MAX_HISTORY_MESSAGES)
    {
        Console.WriteLine();
        ProgramUtilities.LogWarn("系统", "对话历史过长，正在清理...");
        var systemMsg = history.FirstOrDefault(m => m.Role == AuthorRole.System);
        var recentMessages = history.Skip(history.Count - 4).ToList();
        history.Clear();
        if (systemMsg != null) history.Add(systemMsg);
        foreach (var msg in recentMessages) history.Add(msg);
        messageCount = recentMessages.Count / 2;
        ProgramUtilities.LogInfo("系统", $"已清理，保留 {messageCount} 轮对话");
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
        ProgramUtilities.LogInfo("系统", "已中断当前回复");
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
        ProgramUtilities.LogError("系统", "对话历史超过模型限制，正在清理...");
        var systemMsg = history.FirstOrDefault(m => m.Role == AuthorRole.System);
        history.Clear();
        if (systemMsg != null) history.Add(systemMsg);
        messageCount = 0;
        ProgramUtilities.LogInfo("系统", "请重新描述需求");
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
ProgramUtilities.LogInfo("系统", "正在清理资源...");
await pluginManager.DisposeAsync();
ProgramUtilities.LogSuccess("系统", "资源清理完成");
Console.WriteLine();
Console.WriteLine("👋 感谢使用 AIds Agent，再见！");


// ============================================================
// 辅助方法
// ============================================================

void TryExtractTestPlan(string responseText, ref string? lastGeneratedPlanJson)
{
    try
    {
        var jsonCandidate = ExtractJsonCandidate(responseText);
        if (string.IsNullOrWhiteSpace(jsonCandidate))
        {
            return;
        }

        if (TestPlanNormalizer.TryNormalizeTestPlanJson(jsonCandidate, JsonSerializerOption, out var normalized, out _))
        {
            var testPlan = JsonSerializer.Deserialize<TestPlan>(normalized, JsonSerializerOption);
            if (testPlan?.Steps != null && testPlan.Steps.Count > 0)
            {
                lastGeneratedPlanJson = normalized;
                Console.WriteLine();
                ProgramUtilities.LogSuccess("提示", "检测到测试计划，如需保存请输入: save-plan [计划名称]");
                Console.WriteLine();
            }
        }
    }
    catch
    {
        // 无法提取或验证失败，忽略
    }
}

string ExtractJsonCandidate(string text)
{
    if (string.IsNullOrWhiteSpace(text)) return string.Empty;

    // 优先围栏代码块
    var fencedStart = text.IndexOf("```", StringComparison.Ordinal);
    if (fencedStart >= 0)
    {
        var fencedEnd = text.IndexOf("```", fencedStart + 3, StringComparison.Ordinal);
        if (fencedEnd > fencedStart)
        {
            var fenced = text.Substring(fencedStart + 3, fencedEnd - (fencedStart + 3));
            fenced = fenced.TrimStart('\r', '\n').Trim();
            if (fenced.StartsWith("json", StringComparison.OrdinalIgnoreCase))
            {
                fenced = fenced[4..].Trim();
            }
            if (fenced.Contains('{') && fenced.Contains('}'))
            {
                return fenced;
            }
        }
    }

    var jsonStart = text.IndexOf('{');
    var jsonEnd = text.LastIndexOf('}');
    if (jsonStart >= 0 && jsonEnd > jsonStart)
    {
        return text.Substring(jsonStart, jsonEnd - jsonStart + 1);
    }

    return string.Empty;
}