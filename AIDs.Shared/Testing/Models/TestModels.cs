using System.Text.Json;
using System.Text.Json.Serialization;

namespace AIDs.Shared.Shared.Models;

/// <summary>
/// API 文档记录
/// </summary>
public sealed class ApiDocument
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
    public string? AuthType { get; set; }
    public List<ApiEndpoint> Endpoints { get; set; } = new();
    public string? RawContent { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// API 端点定义
/// </summary>
public sealed class ApiEndpoint
{
    public string Path { get; set; } = string.Empty;
    public string Method { get; set; } = "GET";
    public string? Summary { get; set; }
    public string? Description { get; set; }
    public List<ApiParameter>? Parameters { get; set; }
    public Dictionary<string, object>? RequestBodyExample { get; set; }
    public Dictionary<int, string>? ResponseExamples { get; set; }
}

/// <summary>
/// API 参数
/// </summary>
public sealed class ApiParameter
{
    public string Name { get; set; } = string.Empty;
    public string In { get; set; } = "query";
    public string Type { get; set; } = "string";
    public bool Required { get; set; }
    public string? Description { get; set; }
}

/// <summary>
/// 测试需求
/// </summary>
public sealed class TestRequirement
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string UserDescription { get; set; } = string.Empty;
    public ApiDocument? ApiDocument { get; set; }
    public Dictionary<string, string> ClarifiedInfo { get; set; } = new();
    public List<string> PendingQuestions { get; set; } = new();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// 请求定义
/// </summary>
public sealed class RequestDefinition
{
    [JsonPropertyName("headers")]
    public Dictionary<string, string>? Headers { get; set; }
    [JsonPropertyName("body")]
    public object? Body { get; set; }
}

/// <summary>
/// 期望定义
/// </summary>
public sealed class ExpectedDefinition
{
    [JsonPropertyName("statusCode")]
    public int? StatusCode { get; set; }
    [JsonPropertyName("responseContains")]
    public List<string>? ResponseContains { get; set; }
    [JsonPropertyName("validationRules")]
    public List<string>? ValidationRules { get; set; }
}

/// <summary>
/// 测试步骤
/// </summary>
public sealed class TestStep
{
    [JsonPropertyName("stepNumber")]
    public int StepNumber { get; set; }
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// 是否跳过该步骤
    /// </summary>
    [JsonPropertyName("skip")]
    public bool Skip { get; set; } = false;
    
    /// <summary>
    /// 步骤类型: "http" (默认) 或 "mcp"
    /// </summary>
    [JsonPropertyName("stepType")]
    public string StepType { get; set; } = "http";
    
    // ==================== HTTP 相关字段 ====================
    [JsonPropertyName("method")]
    public string Method { get; set; } = "GET";
    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;
    [JsonPropertyName("headers")]
    public Dictionary<string, string>? Headers { get; set; }
    // 支持对象/数组/字符串的请求体
    [JsonPropertyName("requestBody")]
    public JsonElement? RequestBody { get; set; }
    
    // ==================== MCP 相关字段 ====================
    /// <summary>
    /// MCP 服务名称（在 PluginManager 中注册的名称）
    /// </summary>
    [JsonPropertyName("mcpServiceName")]
    public string? McpServiceName { get; set; }
    
    /// <summary>
    /// MCP 工具名称
    /// </summary>
    [JsonPropertyName("mcpToolName")]
    public string? McpToolName { get; set; }
    
    /// <summary>
    /// MCP 工具参数（JSON 对象）
    /// </summary>
    [JsonPropertyName("mcpToolArguments")]
    public JsonElement? McpToolArguments { get; set; }
    
    // ==================== 通用字段 ====================
    [JsonPropertyName("assertion")]
    public TestStepAssertion? Assertion { get; set; }
    [JsonPropertyName("variableExtractions")]
    public List<VariableExtraction>? VariableExtractions { get; set; }

    // 兼容示例格式
    [JsonPropertyName("request")]
    public RequestDefinition? Request { get; set; }
    [JsonPropertyName("expected")]
    public ExpectedDefinition? Expected { get; set; }
    
    /// <summary>
    /// 判断是否为 MCP 步骤
    /// </summary>
    [JsonIgnore]
    public bool IsMcpStep => string.Equals(StepType, "mcp", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// 变量提取规则（步骤间数据传递）
/// </summary>
public sealed class VariableExtraction
{
    [JsonPropertyName("variableName")]
    public string VariableName { get; set; } = string.Empty;
    [JsonPropertyName("jsonPath")]
    public string JsonPath { get; set; } = string.Empty;
}

/// <summary>
/// 测试步骤断言
/// </summary>
public sealed class TestStepAssertion
{
    [JsonPropertyName("expectedStatusCode")]
    public int? ExpectedStatusCode { get; set; }
    [JsonPropertyName("expectedResponseContains")]
    public string? ExpectedResponseContains { get; set; }
    [JsonPropertyName("expectedFields")]
    public Dictionary<string, object>? ExpectedFields { get; set; }
}

/// <summary>
/// 测试计划
/// </summary>
public sealed class TestPlan
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;
    [JsonPropertyName("baseUrl")]
    public string BaseUrl { get; set; } = string.Empty;
    [JsonPropertyName("apiPathPrefix")]
    public string? ApiPathPrefix { get; set; }
    [JsonPropertyName("originalApiPathPrefix")]
    public string? OriginalApiPathPrefix { get; set; }
    [JsonPropertyName("steps")]
    public List<TestStep> Steps { get; set; } = new();
    [JsonPropertyName("status")]
    public TestPlanStatus Status { get; set; } = TestPlanStatus.Draft;
    [JsonPropertyName("createdAt")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// 测试计划状态
/// </summary>
public enum TestPlanStatus
{
    Draft,
    Confirmed,
    Running,
    Completed,
    Cancelled
}

/// <summary>
/// 测试步骤执行结果
/// </summary>
public sealed class TestStepResult
{
    [JsonPropertyName("stepNumber")]
    public int StepNumber { get; set; }
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;
    
    /// <summary>
    /// 步骤类型: "http" 或 "mcp"
    /// </summary>
    [JsonPropertyName("stepType")]
    public string StepType { get; set; } = "http";
    
    [JsonPropertyName("status")]
    public TestStepStatus Status { get; set; }
    
    // ==================== HTTP 结果字段 ====================
    [JsonPropertyName("responseBody")]
    public string? ResponseBody { get; set; }
    [JsonPropertyName("statusCode")]
    public int? StatusCode { get; set; }
    [JsonPropertyName("responseHeaders")]
    public Dictionary<string, string>? ResponseHeaders { get; set; }
    
    // ==================== MCP 结果字段 ====================
    /// <summary>
    /// MCP 服务名称
    /// </summary>
    [JsonPropertyName("mcpServiceName")]
    public string? McpServiceName { get; set; }
    
    /// <summary>
    /// MCP 工具名称
    /// </summary>
    [JsonPropertyName("mcpToolName")]
    public string? McpToolName { get; set; }
    
    /// <summary>
    /// MCP 工具返回结果
    /// </summary>
    [JsonPropertyName("mcpResult")]
    public string? McpResult { get; set; }
    
    // ==================== 通用字段 ====================
    [JsonPropertyName("extractedVariables")]
    public Dictionary<string, string>? ExtractedVariables { get; set; }
    [JsonPropertyName("executionTime")]
    public TimeSpan ExecutionTime { get; set; }
    [JsonPropertyName("errorMessage")]
    public string? ErrorMessage { get; set; }
    [JsonPropertyName("executedAt")]
    public DateTimeOffset ExecutedAt { get; set; }
}

/// <summary>
/// 测试步骤状态
/// </summary>
public enum TestStepStatus
{
    Pending,
    Running,
    Passed,
    Failed,
    Skipped
}

/// <summary>
/// 测试执行报告
/// </summary>
public sealed class TestReport
{
    [JsonPropertyName("testPlanId")]
    public string TestPlanId { get; set; } = string.Empty;
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("startTime")]
    public DateTimeOffset StartTime { get; set; }
    [JsonPropertyName("endTime")]
    public DateTimeOffset? EndTime { get; set; }
    [JsonPropertyName("totalSteps")]
    public int TotalSteps { get; set; }
    [JsonPropertyName("passedSteps")]
    public int PassedSteps { get; set; }
    [JsonPropertyName("failedSteps")]
    public int FailedSteps { get; set; }
    [JsonPropertyName("skippedSteps")]
    public int SkippedSteps { get; set; }
    [JsonPropertyName("stepResults")]
    public List<TestStepResult> StepResults { get; set; } = new();

    public string GetSummary()
    {
        var duration = EndTime.HasValue ? EndTime.Value - StartTime : TimeSpan.Zero;
        var successRate = TotalSteps > 0 ? PassedSteps * 100.0 / TotalSteps : 0;
        return $"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n" +
               $"?? 测试执行报告\n" +
               $"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n" +
               $"总计: {TotalSteps} 步 | 通过: {PassedSteps} ? | 失败: {FailedSteps} ? | 跳过: {SkippedSteps} ??\n" +
               $"耗时: {duration.TotalSeconds:F2}s | 成功率: {successRate:F1}%\n" +
               $"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━";
    }
}
