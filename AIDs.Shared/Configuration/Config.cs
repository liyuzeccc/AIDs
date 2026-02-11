using System.Text.Json.Serialization;

namespace AIDs.Shared.Shared.Configuration;

/// <summary>
/// 智能体配置（根节点）
/// </summary>
public class AgentConfig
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
    /// MCP 服务列表配置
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
public class ModelConfig
{
    /// <summary>
    /// 模型 ID
    /// </summary>
    public string ModelId { get; set; } = "deepseek-chat";

    /// <summary>
    /// API 密钥，支持环境变量配置，如 ${DEEPSEEK_API_KEY}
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
public class MilvusConfig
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
    /// 是否使用 SSL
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
    /// Skill 存储集合名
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
public class BuiltInPluginsConfig
{
    /// <summary>
    /// API 文档插件
    /// </summary>
    public bool ApiDocument { get; set; } = true;

    /// <summary>
    /// 内置测试规划插件
    /// </summary>
    public bool TestPlanner { get; set; } = true;

    /// <summary>
    /// 内置测试执行功能
    /// </summary>
    public bool TestExecutor { get; set; } = true;

    /// <summary>
    /// 内置加密插件
    /// </summary>
    public bool Crypto { get; set; } = true;

    /// <summary>
    /// 内置规划持久化插件
    /// </summary>
    public bool PlanPersistence { get; set; } = true;

    /// <summary>
    /// 内置动态 Skill 管理，支持从指定目录加载 Skills。
    /// </summary>
    public bool Skill { get; set; } = true;

    /// <summary>
    /// Skill 目录路径，默认: ~/.claude/skills。
    /// </summary>
    public string? SkillsPath { get; set; }
}

/// <summary>
/// MCP 服务配置
/// </summary>
public class McpServiceConfig
{
    /// <summary>
    /// 服务名称（唯一识别符）
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// 服务类型（stdio | http | inprocess）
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
    /// Stdio 服务配置
    /// </summary>
    public StdioConfig? Stdio { get; set; }

    /// <summary>
    /// HTTP 服务配置
    /// </summary>
    public HttpConfig? Http { get; set; }

    /// <summary>
    /// 自定义工具配置（InProcess 服务类型）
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
    Stdio,
    Http,
    InProcess
}

/// <summary>
/// Stdio MCP 配置
/// </summary>
public class StdioConfig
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
    /// 超时时间（秒）
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>
/// HTTP MCP 配置
/// </summary>
public class HttpConfig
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
/// 自定义工具配置
/// </summary>
public class InProcessToolConfig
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
    /// 工具处理器类型（预置值：time, mongo, http）
    /// </summary>
    public string Handler { get; set; } = "";

    /// <summary>
    /// 工具参数配置
    /// </summary>
    public Dictionary<string, object>? Parameters { get; set; }
}

/// <summary>
/// 自定义工具配置（自 HTTP 方式）
/// </summary>
public class CustomToolConfig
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
    /// 工具的 API 端点
    /// </summary>
    public string Endpoint { get; set; } = "";

    /// <summary>
    /// HTTP 方法（GET、POST、PUT、DELETE）
    /// </summary>
    public string Method { get; set; } = "GET";

    /// <summary>
    /// 工具参数 JSON Schema
    /// </summary>
    public string? Schema { get; set; }

    /// <summary>
    /// 自定义请求头
    /// </summary>
    public Dictionary<string, string>? Headers { get; set; }
}
