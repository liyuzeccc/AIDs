// 导入共享库中的类型
using AIDs.Shared.Shared.Configuration;
using AIDs.Shared.Shared.Mcp.Implementation;
using AIDs.Shared.Testing.Plugins;
using AIDs.Shared.Testing.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel;
using MongoDB.Driver;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AIDs.Shared.Plugins.Dynamic;

/// <summary>
/// 动态插件管理器 - 负责加载、管理和卸载插件，同时实现 MCP 客户端解析
/// </summary>
public sealed class PluginManager : IAsyncDisposable, AIDs.Shared.Shared.Mcp.IMcpClientResolver
{
    private readonly Kernel _kernel;
    private readonly AgentConfig _config;
    private readonly List<IAsyncDisposable> _disposables = [];
    private readonly Dictionary<string, object> _loadedPlugins = [];
    private readonly Dictionary<string, AIDs.Shared.Shared.Mcp.IMcpClient> _mcpClients = [];
    
    private static readonly Regex EnvVarPattern = new(@"\$\{([^}]+)\}", RegexOptions.Compiled);
    
    public AgentConfig Config => _config;
    
    /// <summary>
    /// Skill 管理器（动态加载后可用）
    /// </summary>
    public SkillManager? SkillManager { get; private set; }
    
    /// <summary>
    /// 已加载的插件名称
    /// </summary>
    public IReadOnlyCollection<string> LoadedPlugins => _loadedPlugins.Keys.ToList();

    private PluginManager(Kernel kernel, AgentConfig config)
    {
        _kernel = kernel;
        _config = config;
    }

    #region IMcpClientResolver 实现

    /// <summary>
    /// 根据服务名称获取 MCP 客户端
    /// </summary>
    public AIDs.Shared.Shared.Mcp.IMcpClient? GetMcpClient(string serviceName)
    {
        return _mcpClients.TryGetValue(serviceName, out var client) ? client : null;
    }

    /// <summary>
    /// 获取所有已注册的 MCP 服务名称
    /// </summary>
    public IReadOnlyCollection<string> GetRegisteredServiceNames()
    {
        return _mcpClients.Keys.ToList();
    }

    /// <summary>
    /// 检查指定的 MCP 服务是否存在
    /// </summary>
    public bool HasService(string serviceName)
    {
        return _mcpClients.ContainsKey(serviceName);
    }

    #endregion

    /// <summary>
    /// 从配置文件创建插件管理器
    /// </summary>
    public static async Task<PluginManager> CreateAsync(Kernel kernel, string configPath = "appsettings.json")
    {
        var config = LoadConfig(configPath);
        var manager = new PluginManager(kernel, config);
        await manager.InitializeAsync();
        return manager;
    }

    /// <summary>
    /// 从配置对象创建插件管理器
    /// </summary>
    public static async Task<PluginManager> CreateAsync(Kernel kernel, AgentConfig config)
    {
        var manager = new PluginManager(kernel, config);
        await manager.InitializeAsync();
        return manager;
    }

    /// <summary>
    /// 初始化所有插件
    /// </summary>
    private async Task InitializeAsync()
    {
        // 1. 加载内置插件（不包含需要 MCP 解析器的插件）
        LoadBuiltInPlugins();

        // 2. 加载 MCP 服务
        await LoadMcpServicesAsync();

        // 3. 加载自定义工具
        LoadCustomTools();
        
        // 4. 加载需要 MCP 解析器的插件（在 MCP 服务加载后）
        LoadMcpDependentPlugins();
        
        // 5. 加载动态 Skill 插件
        await LoadSkillPluginAsync();
    }
    
    /// <summary>
    /// 加载 Skill 插件（支持渐进式按需加载）
    /// </summary>
    private async Task LoadSkillPluginAsync()
    {
        if (!_config.BuiltInPlugins.Skill) return;
        
        try
        {
            var skillManager = new SkillManager(_config.BuiltInPlugins.SkillsPath);
            await skillManager.ScanSkillsAsync();
            
            // 保存引用以便外部访问
            SkillManager = skillManager;
            
            var plugin = new SkillPlugin(skillManager);
            _kernel.Plugins.AddFromObject(plugin, "Skill");
            _loadedPlugins["Skill"] = plugin;
            
            Console.WriteLine("[插件] ✓ Skill 已加载（动态渐进式加载）");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[插件] ✗ Skill 加载失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 加载内置插件
    /// </summary>
    private void LoadBuiltInPlugins()
    {
        var plugins = _config.BuiltInPlugins;

        if (plugins.ApiDocument)
        {
            var plugin = new ApiDocumentPlugin();
            _kernel.Plugins.AddFromObject(plugin, "ApiDocument");
            _loadedPlugins["ApiDocument"] = plugin;
            Console.WriteLine("[插件] ✓ ApiDocument 已加载");
        }

        // TestPlanner 移到 LoadMcpDependentPlugins 中，以便能访问 MCP 服务列表

        if (plugins.PlanPersistence)
        {
            var storageService = new TestPlanStorageService(AppContext.BaseDirectory);
            var plugin = new TestPlanPersistencePlugin(storageService);
            _kernel.Plugins.AddFromObject(plugin, "PlanPersistence");
            _loadedPlugins["PlanPersistence"] = plugin;
            Console.WriteLine("[插件] ✓ PlanPersistence 已加载");
        }

        if (plugins.Crypto)
        {
            var plugin = new CryptoPlugin();
            _kernel.Plugins.AddFromObject(plugin, "Crypto");
            _loadedPlugins["Crypto"] = plugin;
            Console.WriteLine("[插件] ✓ Crypto 已加载");
        }

        // Skill 插件在 InitializeAsync 中异步加载
    }

    /// <summary>
    /// 加载依赖 MCP 解析器的插件（在 MCP 服务加载后调用）
    /// </summary>
    private void LoadMcpDependentPlugins()
    {
        var plugins = _config.BuiltInPlugins;

        if (plugins.TestPlanner)
        {
            // 传入 this 作为 IMcpClientResolver
            var plugin = new TestPlannerPlugin(_kernel, this);
            _kernel.Plugins.AddFromObject(plugin, "TestPlanner");
            _loadedPlugins["TestPlanner"] = plugin;
            Console.WriteLine("[插件] ✓ TestPlanner 已加载（支持 MCP 步骤）");
            
            // 加载优化版测试计划生成插件
            var optimizedPlugin = new OptimizedTestPlannerPlugin(_kernel, this);
            _kernel.Plugins.AddFromObject(optimizedPlugin, "OptimizedPlanner");
            _loadedPlugins["OptimizedPlanner"] = optimizedPlugin;
            Console.WriteLine("[插件] ✓ OptimizedPlanner 已加载（v3 流程）");
        }
    }

    /// <summary>
    /// 加载 MCP 服务
    /// </summary>
    private async Task LoadMcpServicesAsync()
    {
        foreach (var serviceConfig in _config.McpServices.Where(s => s.Enabled))
        {
            try
            {
                AIDs.Shared.Shared.Mcp.IMcpClient? client = serviceConfig.Type switch
                {
                    McpServiceType.Stdio => await LoadStdioMcpAsync(serviceConfig),
                    McpServiceType.InProcess => LoadInProcessMcp(serviceConfig),
                    McpServiceType.Http => null, // TODO: 实现 HTTP MCP
                    _ => null
                };

                if (client is not null)
                {
                    // 注册到 MCP 客户端映射
                    _mcpClients[serviceConfig.Name] = client;
                    
                    var plugin = new McpPlugin(client);
                    _kernel.Plugins.AddFromObject(plugin, serviceConfig.Name);
                    _loadedPlugins[serviceConfig.Name] = plugin;

                    if (client is IAsyncDisposable disposable)
                    {
                        _disposables.Add(disposable);
                    }

                    Console.WriteLine($"[MCP] ✓ {serviceConfig.Name} 已加载 ({serviceConfig.Type})");
                    if (!string.IsNullOrEmpty(serviceConfig.Description))
                    {
                        Console.WriteLine($"       {serviceConfig.Description}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MCP] ✗ {serviceConfig.Name} 加载失败: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 加载 Stdio MCP 服务
    /// </summary>
    private async Task<AIDs.Shared.Shared.Mcp.IMcpClient?> LoadStdioMcpAsync(McpServiceConfig config)
    {
        if (config.Stdio == null)
        {
            Console.WriteLine($"[MCP] ✗ {config.Name} 缺少 Stdio 配置");
            return null;
        }

        var command = config.Stdio.Command;
        // Windows 下自动添加 .cmd 后缀
        if (OperatingSystem.IsWindows() && !command.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) &&
            !command.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            var cmdPath = $"{command}.cmd";
            if (File.Exists(cmdPath) || ExistsInPath(cmdPath))
            {
                command = cmdPath;
            }
        }

        var client = await StdioMcpClient.StartAsync(
            command: command,
            arguments: ResolveEnvVariables(config.Stdio.Arguments),
            workingDirectory: config.Stdio.WorkingDirectory ?? Environment.CurrentDirectory
        );

        return client;
    }

    /// <summary>
    /// 加载内置 MCP 服务（支持特殊服务类型）
    /// </summary>
    private AIDs.Shared.Shared.Mcp.IMcpClient? LoadInProcessMcp(McpServiceConfig config)
    {
        // 特殊处理：Crypto 服务
        if (config.Name.Equals("Crypto", StringComparison.OrdinalIgnoreCase) ||
            config.Name.Equals("CryptoService", StringComparison.OrdinalIgnoreCase) ||
            config.Tools?.Any(t => t.Handler.StartsWith("crypto.", StringComparison.OrdinalIgnoreCase)) == true)
        {
            var server = AIDs.Shared.Mcp.CryptoMcpTools.CreateServer();
            return new InProcessMcpClient(server);
        }

        if (config.Tools == null || config.Tools.Count == 0)
        {
            return null;
        }

        var mcpServer = new InProcessMcpServer();

        foreach (var tool in config.Tools)
        {
            var handler = CreateToolHandler(tool);
            if (handler != null)
            {
                var schema = JsonDocument.Parse(CreateToolSchema(tool)).RootElement;
                mcpServer.AddTool(tool.Name, tool.Description, schema, handler);
            }
        }

        return new InProcessMcpClient(mcpServer);
    }

    /// <summary>
    /// 创建工具处理器
    /// </summary>
    private Func<JsonElement, Task<object>>? CreateToolHandler(InProcessToolConfig tool)
    {
        var handler = tool.Handler.ToLowerInvariant();

        if (handler is "time" or "time.now")
        {
            return _ => Task.FromResult<object>(new { now = DateTimeOffset.Now.ToString("O") });
        }
        
        if (handler == "mongo.ping")
        {
            return async args =>
            {
                var connStr = tool.Parameters?.GetValueOrDefault("connectionString")?.ToString() 
                    ?? "mongodb://127.0.0.1:27017";
                var client = new MongoClient(connStr);
                var db = args.GetProperty("database").GetString() ?? "test";
                await client.GetDatabase(db).RunCommandAsync<object>("{ping:1}");
                return new { status = "ok", database = db };
            };
        }
        
        if (handler == "http.get")
        {
            return async args =>
            {
                var url = args.GetProperty("url").GetString();
                using var http = new HttpClient();
                var response = await http.GetStringAsync(url);
                return new { status = "ok", response };
            };
        }
        
        if (handler == "echo")
        {
            return args => Task.FromResult<object>(new { echo = args.ToString() });
        }
        
        return null;
    }

    /// <summary>
    /// 创建工具 Schema
    /// </summary>
    private static string CreateToolSchema(InProcessToolConfig tool)
    {
        var handler = tool.Handler.ToLowerInvariant();

        return handler switch
        {
            "time" or "time.now" => """{"type":"object","properties":{}}""",
            "mongo.ping" => """{"type":"object","properties":{"database":{"type":"string"}},"required":["database"]}""",
            "http.get" => """{"type":"object","properties":{"url":{"type":"string"}},"required":["url"]}""",
            "echo" => """{"type":"object","properties":{"message":{"type":"string"}}}""",
            _ => """{"type":"object","properties":{}}"""
        };
    }

    /// <summary>
    /// 加载自定义工具
    /// </summary>
    private void LoadCustomTools()
    {
        foreach (var tool in _config.CustomTools.Where(t => t.Enabled))
        {
            try
            {
                var plugin = new HttpToolPlugin(tool);
                _kernel.Plugins.AddFromObject(plugin, tool.Name);
                _loadedPlugins[tool.Name] = plugin;
                Console.WriteLine($"[工具] ✓ {tool.Name} 已加载 (HTTP {tool.Method})");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[工具] ✗ {tool.Name} 加载失败: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 动态添加 MCP 服务
    /// </summary>
    public async Task<bool> AddMcpServiceAsync(McpServiceConfig config)
    {
        if (_loadedPlugins.ContainsKey(config.Name))
        {
            Console.WriteLine($"[MCP] ✗ {config.Name} 已存在");
            return false;
        }

        _config.McpServices.Add(config);
        
        try
        {
            AIDs.Shared.Shared.Mcp.IMcpClient? client = config.Type switch
            {
                McpServiceType.Stdio => await LoadStdioMcpAsync(config),
                McpServiceType.InProcess => LoadInProcessMcp(config),
                _ => null
            };

            if (client is not null)
            {
                // 注册到 MCP 客户端映射
                _mcpClients[config.Name] = client;
                
                var plugin = new McpPlugin(client);
                _kernel.Plugins.AddFromObject(plugin, config.Name);
                _loadedPlugins[config.Name] = plugin;

                if (client is IAsyncDisposable disposable)
                {
                    _disposables.Add(disposable);
                }

                Console.WriteLine($"[MCP] ✓ {config.Name} 动态加载成功");
                return true;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[MCP] ✓ {config.Name} 动态加载失败: {ex.Message}");
        }

        return false;
    }

    /// <summary>
    /// 移除插件
    /// </summary>
    public bool RemovePlugin(string name)
    {
        if (!_loadedPlugins.TryGetValue(name, out _))
        {
            return false;
        }

        _kernel.Plugins.Remove(_kernel.Plugins[name]);
        _loadedPlugins.Remove(name);
        _mcpClients.Remove(name); // 同时移除 MCP 客户端映射
        
        Console.WriteLine($"[插件] ✓ {name} 已移除");
        return true;
    }

    /// <summary>
    /// 获取已加载插件信息
    /// </summary>
    public IEnumerable<PluginInfo> GetPluginInfos()
    {
        foreach (var (name, plugin) in _loadedPlugins)
        {
            var kernelPlugin = _kernel.Plugins.FirstOrDefault(p => p.Name == name);
            yield return new PluginInfo
            {
                Name = name,
                Type = plugin.GetType().Name,
                FunctionCount = kernelPlugin?.Count() ?? 0,
                Functions = kernelPlugin?.Select(f => f.Name).ToList() ?? []
            };
        }
    }

    /// <summary>
    /// 获取插件实例
    /// </summary>
    public T? GetPlugin<T>(string name) where T : class
    {
        return _loadedPlugins.TryGetValue(name, out var plugin) ? plugin as T : null;
    }

    /// <summary>
    /// 加载配置文件
    /// </summary>
    private static AgentConfig LoadConfig(string configPath)
    {
        if (!File.Exists(configPath))
        {
            Console.WriteLine($"[配置] ✗ 配置文件不存在: {configPath}，使用默认配置");
            return new AgentConfig();
        }

        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile(configPath, optional: true)
            .AddEnvironmentVariables()
            .Build();

        var config = new AgentConfig();
        configuration.GetSection("Agent").Bind(config);

        // 解析环境变量
        ResolveConfigEnvVariables(config);

        return config;
    }

    /// <summary>
    /// 解析配置中的环境变量
    /// </summary>
    private static void ResolveConfigEnvVariables(AgentConfig config)
    {
        config.MainModel.ApiKey = ResolveEnvVariables(config.MainModel.ApiKey);
        if (config.VisionModel != null)
        {
            config.VisionModel.ApiKey = ResolveEnvVariables(config.VisionModel.ApiKey);
        }
    }

    /// <summary>
    /// 解析字符串中的环境变量（${VAR_NAME} 格式）
    /// </summary>
    private static string ResolveEnvVariables(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;

        return EnvVarPattern.Replace(input, match =>
        {
            var varName = match.Groups[1].Value;
            return Environment.GetEnvironmentVariable(varName) ?? match.Value;
        });
    }

    /// <summary>
    /// 检查命令是否在 PATH 中存在
    /// </summary>
    private static bool ExistsInPath(string command)
    {
        var paths = Environment.GetEnvironmentVariable("PATH")?.Split(Path.PathSeparator) ?? [];
        return paths.Any(p => File.Exists(Path.Combine(p, command)));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var disposable in _disposables)
        {
            try
            {
                await disposable.DisposeAsync();
            }
            catch { }
        }
        _disposables.Clear();
        _loadedPlugins.Clear();
        _mcpClients.Clear();
    }
}

/// <summary>
/// 插件信息
/// </summary>
public sealed class PluginInfo
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public int FunctionCount { get; set; }
    public List<string> Functions { get; set; } = [];
}

/// <summary>
/// HTTP 工具插件（动态创建）
/// </summary>
public sealed class HttpToolPlugin
{
    private readonly CustomToolConfig _config;
    private readonly HttpClient _httpClient = new();

    public HttpToolPlugin(CustomToolConfig config)
    {
        _config = config;
        if (config.Headers != null)
        {
            foreach (var header in config.Headers)
            {
                _httpClient.DefaultRequestHeaders.TryAddWithoutValidation(header.Key, header.Value);
            }
        }
    }

    [Microsoft.SemanticKernel.KernelFunction]
    public async Task<string> ExecuteAsync(string? parameters = null)
    {
        var url = _config.Endpoint;
        var method = _config.Method ?? "GET";
        
        // 简单参数替换
        if (!string.IsNullOrEmpty(parameters))
        {
            try
            {
                var paramDict = JsonSerializer.Deserialize<Dictionary<string, string>>(parameters);
                if (paramDict != null)
                {
                    foreach (var (key, value) in paramDict)
                    {
                        url = url.Replace($"{{{key}}}", value);
                    }
                }
            }
            catch { }
        }

        var response = method.ToUpperInvariant() switch
        {
            "POST" => await _httpClient.PostAsync(url, new StringContent(parameters ?? "", System.Text.Encoding.UTF8, "application/json")),
            "PUT" => await _httpClient.PutAsync(url, new StringContent(parameters ?? "", System.Text.Encoding.UTF8, "application/json")),
            "DELETE" => await _httpClient.DeleteAsync(url),
            _ => await _httpClient.GetAsync(url)
        };

        return await response.Content.ReadAsStringAsync();
    }
}
