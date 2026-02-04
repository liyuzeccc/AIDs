using System.Text.Json.Serialization;

namespace AIDs.Plugins.Dynamic;

/// <summary>
/// 智能体配置（根节点）
/// </summary>
public sealed class AgentConfig
{
    /// <summary>
    /// 主模型配置
    /// </summary>
    public ModelConfig MainModel { get; set; } = new();

    /// <summary>
    /// 视觉模型配置
    /// </summary>
    public ModelConfig? VisionModel { get; set; }

    /// <summary>
    /// 嵌入模型配置
    /// </summary>
    public ModelConfig? EmbeddingModel { get; set; }

    /// <summary>
    /// Milvus 配置
    /// </summary>
    public MilvusConfig? Milvus { get; set; }

    /// <summary>
    /// 内置插件配置
    /// </summary>
    public BuiltInPluginsConfig BuiltInPlugins { get; set; } = new();

    /// <summary>
    /// MCP 服务配置列表
    /// </summary>
    public List<McpServiceConfig> McpServices { get; set; } = [];

    /// <summary>
    /// 自定义工具配置
    /// </summary>
    public List<CustomToolConfig> CustomTools { get; set; } = [];
}

/// <summary>
/// 模型配置
/// </summary>
public sealed class ModelConfig
{
    /// <summary>
    /// 模型 ID
    /// </summary>
    public string ModelId { get; set; } = "deepseek-chat";

    /// <summary>
    /// API 密钥（支持环境变量引用，如 ${DEEPSEEK_API_KEY}）
    /// </summary>
    public string ApiKey { get; set; } = "";

    /// <summary>
    /// API 端点
    /// </summary>
    public string Endpoint { get; set; } = "https://api.deepseek.com";

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Milvus 配置
/// </summary>
public sealed class MilvusConfig
{
    /// <summary>
    /// 是否启用
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// 地址
    /// </summary>
    public string Endpoint { get; set; } = "";

    /// <summary>
    /// 端口
    /// </summary>
    public int Port { get; set; } = 19530;

    /// <summary>
    /// 是否启用 SSL
    /// </summary>
    public bool UseSsl { get; set; }

    /// <summary>
    /// 用户名
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// 密码
    /// </summary>
    public string? Password { get; set; }

    /// <summary>
    /// 数据库名
    /// </summary>
    public string Database { get; set; } = "default";

    /// <summary>
    /// Skill 存储的集合
    /// </summary>
    public string SkillCollection { get; set; } = "skills";

    /// <summary>
    /// 向量维度
    /// </summary>
    public int VectorDimension { get; set; }
}

/// <summary>
/// 内置插件配置
/// </summary>
public sealed class BuiltInPluginsConfig
{
    /// <summary>
    /// 启用 API 文档插件
    /// </summary>
    public bool ApiDocument { get; set; } = true;

    /// <summary>
    /// 启用测试计划插件
    /// </summary>
    public bool TestPlanner { get; set; } = true;

    /// <summary>
    /// 启用测试执行插件
    /// </summary>
    public bool TestExecutor { get; set; } = true;

    /// <summary>
    /// 启用加密插件
    /// </summary>
    public bool Crypto { get; set; } = true;

    /// <summary>
    /// 启用计划持久化插件
    /// </summary>
    public bool PlanPersistence { get; set; } = true;

    /// <summary>
    /// 启用动态 Skill 加载插件（支持渐进式按需加载 Skills）
    /// </summary>
    public bool Skill { get; set; } = true;

    /// <summary>
    /// Skill 目录路径（默认: ~/.claude/skills）
    /// </summary>
    public string? SkillsPath { get; set; }
}

/// <summary>
/// MCP 服务配置
/// </summary>
public sealed class McpServiceConfig
{
    /// <summary>
    /// 服务名称（唯一标识）
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// 服务类型：stdio | http | inprocess
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public McpServiceType Type { get; set; } = McpServiceType.Stdio;

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Stdio 类型配置
    /// </summary>
    public StdioConfig? Stdio { get; set; }

    /// <summary>
    /// HTTP 类型配置
    /// </summary>
    public HttpConfig? Http { get; set; }

    /// <summary>
    /// 内置工具配置（InProcess 类型）
    /// </summary>
    public List<InProcessToolConfig>? Tools { get; set; }

    /// <summary>
    /// 环境变量
    /// </summary>
    public Dictionary<string, string>? Environment { get; set; }
}

/// <summary>
/// MCP 服务类型
/// </summary>
public enum McpServiceType
{
    /// <summary>
    /// 标准输入输出（命令行启动）
    /// </summary>
    Stdio,

    /// <summary>
    /// HTTP/SSE 方式
    /// </summary>
    Http,

    /// <summary>
    /// 进程内（内置工具）
    /// </summary>
    InProcess
}

/// <summary>
/// Stdio MCP 配置
/// </summary>
public sealed class StdioConfig
{
    /// <summary>
    /// 命令（如 npx, python, node）
    /// </summary>
    public string Command { get; set; } = "";

    /// <summary>
    /// 命令参数
    /// </summary>
    public string Arguments { get; set; } = "";

    /// <summary>
    /// 工作目录
    /// </summary>
    public string? WorkingDirectory { get; set; }

    /// <summary>
    /// 启动超时（秒）
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>
/// HTTP MCP 配置
/// </summary>
public sealed class HttpConfig
{
    /// <summary>
    /// 服务 URL
    /// </summary>
    public string Url { get; set; } = "";

    /// <summary>
    /// 请求头
    /// </summary>
    public Dictionary<string, string>? Headers { get; set; }
}

/// <summary>
/// 内置工具配置
/// </summary>
public sealed class InProcessToolConfig
{
    /// <summary>
    /// 工具名称
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// 工具描述
    /// </summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// 处理器类型（预定义：time, mongo, http）
    /// </summary>
    public string Handler { get; set; } = "";

    /// <summary>
    /// 处理器参数
    /// </summary>
    public Dictionary<string, object>? Parameters { get; set; }
}

/// <summary>
/// 自定义工具配置（简单 HTTP 调用）
/// </summary>
public sealed class CustomToolConfig
{
    /// <summary>
    /// 工具名称
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// 工具描述
    /// </summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// HTTP 方法
    /// </summary>
    public string Method { get; set; } = "GET";

    /// <summary>
    /// URL 模板（支持 {param} 占位符）
    /// </summary>
    public string UrlTemplate { get; set; } = "";

    /// <summary>
    /// 请求头
    /// </summary>
    public Dictionary<string, string>? Headers { get; set; }

    /// <summary>
    /// 参数定义
    /// </summary>
    public List<ToolParameterConfig>? Parameters { get; set; }
}

/// <summary>
/// 工具参数配置
/// </summary>
public sealed class ToolParameterConfig
{
    /// <summary>
    /// 参数名
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// 参数描述
    /// </summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// 参数类型：string, number, boolean
    /// </summary>
    public string Type { get; set; } = "string";

    /// <summary>
    /// 是否必填
    /// </summary>
    public bool Required { get; set; } = true;

    /// <summary>
    /// 默认值
    /// </summary>
    public object? Default { get; set; }
}
