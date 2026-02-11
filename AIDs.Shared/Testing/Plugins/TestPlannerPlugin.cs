using System.Text.Json;
using AIDs.Shared.Shared.Mcp;
using AIDs.Shared.Shared.Models;
using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace AIDs.Shared.Testing.Plugins;

public sealed class TestPlannerPlugin
{
    private readonly Kernel _kernel;
    private readonly IMcpClientResolver? _mcpClientResolver;

    public TestPlannerPlugin(Kernel kernel) : this(kernel, null)
    {
    }

    public TestPlannerPlugin(Kernel kernel, IMcpClientResolver? mcpClientResolver)
    {
        _kernel = kernel;
        _mcpClientResolver = mcpClientResolver;
    }

    [KernelFunction, Description("获取当前可用的 MCP 服务列表")]
    public string GetAvailableMcpServices()
    {
        if (_mcpClientResolver == null)
        {
            return "{\"services\":[]}";
        }

        var services = _mcpClientResolver.GetRegisteredServiceNames();
        return JsonSerializer.Serialize(new { services });
    }

    [KernelFunction, Description("分析用户需求并生成澄清问题")]
    public async Task<string> GenerateClarificationQuestions(
        [Description("用户的测试需求描述")] string requirement,
        [Description("当前 API 文档 JSON")] string? apiDocJson = null)
    {
        // 只在启用调试模式时输出
        var debugMode = Environment.GetEnvironmentVariable("DEBUG_MODE") == "true";
        
        if (debugMode)
        {
            Console.WriteLine($"\n[调试] GenerateClarificationQuestions 被调用");
            Console.WriteLine($"[调试] 需求: {requirement}");
            Console.WriteLine($"[调试] API 文档: {(apiDocJson != null ? $"{apiDocJson.Length} 字符" : "未提供")}");
        }

        var simplifiedApiDoc = BuildSimplifiedApiDoc(apiDocJson, maxEndpoints: 10);

        var prompt = $@"
需求：{requirement}
API：{simplifiedApiDoc}

返回 JSON（最多3个问题，不含任何注释）：
{{""questions"":[""问题1""]}}

缺失信息：URL、认证、测试数据、必填入参
完整返回：{{""questions"":[]}}

重点：JSON中禁止出现任何 // 注释或 /* */ 注释。仅输出纯 JSON。
";

        try
        {
            if (debugMode) Console.WriteLine($"[调试] 生成澄清问题（15秒超时）...");
            
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            
            var result = await _kernel.InvokePromptAsync(
                prompt,
                new KernelArguments(),
                cancellationToken: cts.Token
            );
            
            var resultText = result.ToString().Trim();
            if (debugMode) Console.WriteLine($"[调试] 返回: {resultText.Substring(0, Math.Min(100, resultText.Length))}...");
            
            // 提取并清理 JSON
            resultText = ExtractJsonFromResult(resultText);
            
            return resultText;
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("[警告] 澄清问题生成超时");
            return "{\"questions\":[]}";
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[错误] {ex.Message}");
            return "{\"questions\":[]}";
        }
    }

    [KernelFunction, Description("根据需求和 API 文档生成测试计划")]
    public async Task<string> GenerateTestPlan(
        [Description("用户需求描述")] string requirement,
        [Description("API 文档 JSON 内容（不是文件路径）")] string apiDocJson,
        [Description("澄清的信息 JSON")] string? clarifiedInfoJson = null)
    {
        // 检测并处理文件路径
        apiDocJson = await ResolveApiDocContent(apiDocJson);
        if (apiDocJson.StartsWith("{\"error\""))
        {
            return apiDocJson;
        }
        
        var clarifiedSection = clarifiedInfoJson != null ? $"澄清的信息：\n{clarifiedInfoJson}" : "";
        
        // 获取可用的 MCP 服务列表
        var mcpServicesSection = "";
        if (_mcpClientResolver != null)
        {
            var mcpServices = _mcpClientResolver.GetRegisteredServiceNames();
            if (mcpServices.Count > 0)
            {
                mcpServicesSection = $@"
可用的 MCP 服务：
{string.Join("\n", mcpServices.Select(s => $"- {s}"))}

注意：如果测试需求涉及加密、解密、签名等操作，且有对应的 MCP 服务可用，
应生成 stepType 为 ""mcp"" 的步骤来调用 MCP 服务。
";
            }
        }
        
        var simplifiedApiDoc = BuildSimplifiedApiDoc(apiDocJson, maxEndpoints: 8);
        
        var prompt = $@"
你是 API 测试计划生成专家。

用户需求：{requirement}

API 文档：
{simplifiedApiDoc}

{clarifiedSection}
{mcpServicesSection}

严格输出 JSON 测试计划，字段必须与 TestModels.cs 中 TestPlan/TestStep 定义完全一致（区分大小写）。

字段清单（仅可使用这些字段名）：
- TestPlan: id,name,description,baseUrl,apiPathPrefix,originalApiPathPrefix,steps,status,createdAt
- TestStep: stepNumber,id,name,description,stepType,method,url,headers,requestBody,mcpServiceName,mcpToolName,mcpToolArguments,assertion,variableExtractions,request,expected

关键规则：
1) 步骤数组字段必须是 steps。
2) 变量提取必须使用如下格式：
   ""variableExtractions"": [
     {{ ""variableName"": ""token"", ""jsonPath"": ""data.token"" }}
   ]
3) 禁止使用任何兼容字段名或别名。
4) 字段名必须是 camelCase。
5) requestBody/参数必须严格依据 API 文档结构。

极简示例（仅结构示意）：
{{
  ""name"": ""示例"",
  ""description"": ""示例"",
  ""baseUrl"": ""https://api.example.com"",
  ""steps"": [
    {{
      ""stepNumber"": 1,
      ""stepType"": ""http"",
      ""description"": ""..."",
      ""method"": ""POST"",
      ""url"": ""/path"",
      ""variableExtractions"": [
        {{ ""variableName"": ""token"", ""jsonPath"": ""data.token"" }}
      ]
    }}
  ]
}}

重点：输出的 JSON 中禁止出现任何 // 注释或 /* */ 注释。仅输出纯 JSON，不要解释。
";

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            
            var result = await _kernel.InvokePromptAsync(
                prompt,
                new KernelArguments(),
                cancellationToken: cts.Token
            );
            
            return ExtractJsonFromResult(result.ToString());
        }
        catch (OperationCanceledException)
        {
            return "{\"error\":\"测试计划生成超时\"}";
        }
        catch (Exception ex)
        {
            return $"{{\"error\":\"生成失败: {ex.Message}\"}}";
        }
    }

    [KernelFunction, Description("验证测试计划的完整性")]
    public string ValidateTestPlan(
        [Description("测试计划 JSON")] string testPlanJson)
    {
        try
        {
            var plan = JsonSerializer.Deserialize<TestPlan>(testPlanJson);
            if (plan == null || plan.Steps == null || plan.Steps.Count == 0)
            {
                return "❌ 测试计划为空或无效（缺少 steps 数组）";
            }

            var issues = new List<string>();

            foreach (var step in plan.Steps)
            {
                if (step.IsMcpStep)
                {
                    // MCP 步骤验证
                    if (string.IsNullOrEmpty(step.McpServiceName))
                    {
                        issues.Add($"步骤 {step.StepNumber}: MCP 步骤缺少 mcpServiceName");
                    }
                    if (string.IsNullOrEmpty(step.McpToolName))
                    {
                        issues.Add($"步骤 {step.StepNumber}: MCP 步骤缺少 mcpToolName");
                    }
                }
                else
                {
                    // HTTP 步骤验证
                    if (string.IsNullOrEmpty(step.Url))
                    {
                        issues.Add($"步骤 {step.StepNumber}: HTTP 步骤缺少 URL");
                    }
                    if (string.IsNullOrEmpty(step.Method))
                    {
                        issues.Add($"步骤 {step.StepNumber}: HTTP 步骤缺少 HTTP 方法");
                    }
                }
            }

            return issues.Count > 0
                ? $"⚠️ 发现问题：\n" + string.Join("\n", issues)
                : "✅ 测试计划验证通过";
        }
        catch (Exception ex)
        {
            return $"❌ 验证失败: {ex.Message}";
        }
    }

    /// <summary>
    /// 阶段1：分析需求并匹配相关API端点
    /// </summary>
    [KernelFunction, Description("分析用户需求，匹配相关API端点并提取详细字段信息")]
    public async Task<string> AnalyzeApiEndpoints(
        [Description("用户的测试需求描述")] string requirement,
        [Description("API 文档 JSON 内容（不是文件路径）")] string apiDocJson)
    {
        // 检测并处理文件路径
        apiDocJson = await ResolveApiDocContent(apiDocJson);
        if (apiDocJson.StartsWith("{\"error\""))
        {
            return apiDocJson;
        }
        
        var detailedApiDoc = BuildDetailedApiDoc(apiDocJson);
        
        var prompt = $@"
你是 API 分析专家。分析用户需求，从 API 文档中找出需要使用的端点。

用户需求：{requirement}

API 文档：
{detailedApiDoc}

任务：
1. 识别完成需求所需的 API 端点（按调用顺序）
2. 为每个端点提取完整的字段信息

严格输出 JSON（不含任何注释）：

{{
  ""matchedEndpoints"": [
    {{
      ""order"": 1,
      ""method"": ""POST"",
      ""path"": ""/api/login"",
      ""purpose"": ""用户登录获取token"",
      ""requestFields"": [
        {{""name"": ""username"", ""type"": ""string"", ""required"": true, ""description"": ""用户名""}}
      ],
      ""responseFields"": [
        {{""name"": ""data.token"", ""type"": ""string"", ""description"": ""访问令牌""}}
      ],
      ""dependsOnStep"": null
    }}
  ],
  ""variableFlow"": [
    {{""from"": ""步骤1.data.token"", ""to"": ""步骤2.Authorization""}}
  ]
}}

重点：JSON中禁止出现任何 // 注释或 /* */ 注释。仅输出纯 JSON，不要解释。
";

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var result = await _kernel.InvokePromptAsync(prompt, new KernelArguments(), cancellationToken: cts.Token);
            return ExtractJsonFromResult(result.ToString());
        }
        catch (OperationCanceledException)
        {
            return "{\"error\":\"API分析超时\"}";
        }
        catch (Exception ex)
        {
            return $"{{\"error\":\"分析失败: {ex.Message}\"}}";
        }
    }

    /// <summary>
    /// 阶段2：根据分析结果生成测试步骤大纲
    /// </summary>
    [KernelFunction, Description("根据API分析结果生成测试步骤大纲")]
    public async Task<string> GenerateStepOutline(
        [Description("用户需求")] string requirement,
        [Description("API分析结果 JSON")] string apiAnalysisJson,
        [Description("澄清的信息 JSON")] string? clarifiedInfoJson = null)
    {
        var clarifiedSection = clarifiedInfoJson != null ? $"\n澄清信息：{clarifiedInfoJson}" : "";
        
        // 获取可用的 MCP 服务
        var mcpServicesSection = "";
        if (_mcpClientResolver != null)
        {
            var mcpServices = _mcpClientResolver.GetRegisteredServiceNames();
            if (mcpServices.Count > 0)
            {
                mcpServicesSection = $"\n可用MCP服务：{string.Join(", ", mcpServices)}（如需加密/签名操作可使用）";
            }
        }
        
        var prompt = $@"
你是测试步骤设计专家。根据API分析结果生成测试步骤大纲。

用户需求：{requirement}
{clarifiedSection}
{mcpServicesSection}

API分析结果：
{apiAnalysisJson}

任务：为每个匹配的端点生成测试步骤大纲，包含步骤编号、描述、HTTP方法、URL、需要提取的变量、依赖的变量、步骤类型。

严格输出 JSON（不含任何注释）：
{{
  ""outline"": [
    {{
      ""stepNumber"": 1,
      ""stepType"": ""http"",
      ""description"": ""登录获取token"",
      ""method"": ""POST"",
      ""path"": ""/api/login"",
      ""extractVariables"": [""token""],
      ""usesVariables"": []
    }},
    {{
      ""stepNumber"": 2,
      ""stepType"": ""http"",
      ""description"": ""查询用户列表"",
      ""method"": ""GET"",
      ""path"": ""/api/users"",
      ""extractVariables"": [],
      ""usesVariables"": [""token""]
    }}
  ]
}}

重点：JSON中禁止出现任何 // 注释或 /* */ 注释。仅输出纯 JSON。
";

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var result = await _kernel.InvokePromptAsync(prompt, new KernelArguments(), cancellationToken: cts.Token);
            return ExtractJsonFromResult(result.ToString());
        }
        catch (OperationCanceledException)
        {
            return "{\"error\":\"步骤大纲生成超时\"}";
        }
        catch (Exception ex)
        {
            return $"{{\"error\":\"生成失败: {ex.Message}\"}}";
        }
    }

    /// <summary>
    /// 阶段3：为单个步骤生成详细的请求参数
    /// </summary>
    [KernelFunction, Description("为单个测试步骤生成详细的请求参数")]
    public async Task<string> GenerateStepDetails(
        [Description("步骤大纲 JSON")] string stepOutlineJson,
        [Description("该步骤对应的API端点详情 JSON")] string endpointDetailsJson,
        [Description("前序步骤提取的变量列表")] string? availableVariablesJson = null)
    {
        var variablesSection = availableVariablesJson != null 
            ? $"\n可用变量：{availableVariablesJson}（使用 {{{{变量名}}}} 格式引用）" 
            : "";
        
        var prompt = $@"
你是测试参数生成专家。为测试步骤生成完整的请求参数。

步骤大纲：
{stepOutlineJson}

API端点详情：
{endpointDetailsJson}
{variablesSection}

任务：生成完整的测试步骤 JSON，包含请求体、请求头、断言条件、变量提取规则。

严格输出 JSON（不含任何注释）：
{{
  ""stepNumber"": 1,
  ""stepType"": ""http"",
  ""description"": ""登录获取token"",
  ""method"": ""POST"",
  ""url"": ""/api/login"",
  ""headers"": {{}},
  ""requestBody"": {{""username"": ""testuser"", ""password"": ""test123""}},
  ""assertion"": {{""expectedStatusCode"": 200}},
  ""variableExtractions"": [
    {{""variableName"": ""token"", ""jsonPath"": ""data.token""}}
  ]
}}

重点：JSON中禁止出现任何 // 注释或 /* */ 注释。仅输出纯 JSON，不要解释。
";

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var result = await _kernel.InvokePromptAsync(prompt, new KernelArguments(), cancellationToken: cts.Token);
            return ExtractJsonFromResult(result.ToString());
        }
        catch (OperationCanceledException)
        {
            return "{\"error\":\"步骤详情生成超时\"}";
        }
        catch (Exception ex)
        {
            return $"{{\"error\":\"生成失败: {ex.Message}\"}}";
        }
    }

    /// <summary>
    /// 组合方法：多阶段生成完整测试计划
    /// </summary>
    [KernelFunction, Description("多阶段生成完整测试计划（推荐使用）")]
    public async Task<string> GenerateTestPlanMultiStage(
        [Description("用户需求描述")] string requirement,
        [Description("API 文档 JSON 内容（不是文件路径）")] string apiDocJson,
        [Description("澄清的信息 JSON")] string? clarifiedInfoJson = null)
    {
        var debugMode = Environment.GetEnvironmentVariable("DEBUG_MODE") == "true";
        
        // 检测并处理文件路径
        apiDocJson = await ResolveApiDocContent(apiDocJson);
        if (apiDocJson.StartsWith("{\"error\""))
        {
            return apiDocJson;
        }
        
        try
        {
            // 阶段1：分析API端点
            if (debugMode) Console.WriteLine("[阶段1] 分析API端点...");
            var analysisResult = await AnalyzeApiEndpoints(requirement, apiDocJson);
            if (analysisResult.Contains("\"error\""))
            {
                return analysisResult;
            }
            
            // 阶段2：生成步骤大纲
            if (debugMode) Console.WriteLine("[阶段2] 生成步骤大纲...");
            var outlineResult = await GenerateStepOutline(requirement, analysisResult, clarifiedInfoJson);
            if (outlineResult.Contains("\"error\""))
            {
                return outlineResult;
            }
            
            // 解析大纲和分析结果
            var outline = JsonDocument.Parse(outlineResult);
            var analysis = JsonDocument.Parse(analysisResult);
            
            if (!outline.RootElement.TryGetProperty("outline", out var outlineArray))
            {
                return "{\"error\":\"步骤大纲格式无效\"}";
            }
            
            // 阶段3：为每个步骤生成详情
            if (debugMode) Console.WriteLine("[阶段3] 生成步骤详情...");
            var detailedSteps = new List<JsonElement>();
            var availableVariables = new List<string>();
            
            var matchedEndpoints = analysis.RootElement.TryGetProperty("matchedEndpoints", out var endpoints) 
                ? endpoints 
                : default;
            
            foreach (var stepOutline in outlineArray.EnumerateArray())
            {
                var stepNumber = stepOutline.GetProperty("stepNumber").GetInt32();
                
                // 找到对应的端点详情
                var endpointDetails = "{}";
                if (matchedEndpoints.ValueKind == JsonValueKind.Array)
                {
                    foreach (var ep in matchedEndpoints.EnumerateArray())
                    {
                        if (ep.TryGetProperty("order", out var order) && order.GetInt32() == stepNumber)
                        {
                            endpointDetails = ep.GetRawText();
                            break;
                        }
                    }
                }
                
                var stepDetailResult = await GenerateStepDetails(
                    stepOutline.GetRawText(),
                    endpointDetails,
                    availableVariables.Count > 0 ? JsonSerializer.Serialize(availableVariables) : null
                );
                
                if (!stepDetailResult.Contains("\"error\""))
                {
                    var stepDetail = JsonDocument.Parse(stepDetailResult).RootElement;
                    detailedSteps.Add(stepDetail);
                    
                    // 收集提取的变量
                    if (stepDetail.TryGetProperty("variableExtractions", out var extractions))
                    {
                        foreach (var ext in extractions.EnumerateArray())
                        {
                            if (ext.TryGetProperty("variableName", out var varName))
                            {
                                availableVariables.Add(varName.GetString() ?? "");
                            }
                        }
                    }
                }
            }
            
            // 组装最终测试计划
            var baseUrl = "";
            var apiPathPrefix = "";
            try
            {
                var apiDoc = JsonDocument.Parse(apiDocJson);
                if (apiDoc.RootElement.TryGetProperty("baseUrl", out var bu))
                    baseUrl = bu.GetString() ?? "";
                if (apiDoc.RootElement.TryGetProperty("apiPathPrefix", out var prefix))
                    apiPathPrefix = prefix.GetString() ?? "";
            }
            catch { }
            
            var testPlan = new
            {
                name = $"测试计划 - {requirement.Substring(0, Math.Min(30, requirement.Length))}",
                description = requirement,
                baseUrl = baseUrl,
                apiPathPrefix = apiPathPrefix,
                steps = detailedSteps
            };
            
            return JsonSerializer.Serialize(testPlan, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            return $"{{\"error\":\"多阶段生成失败: {ex.Message}\"}}";
        }
    }

    /// <summary>
    /// 检测输入是否为文件路径，如果是则读取文件内容
    /// </summary>
    private static async Task<string> ResolveApiDocContent(string apiDocJsonOrPath)
    {
        if (string.IsNullOrWhiteSpace(apiDocJsonOrPath))
        {
            return "{\"error\":\"API 文档内容为空\"}";
        }
        
        var trimmed = apiDocJsonOrPath.Trim();
        
        // 如果已经是 JSON 格式，直接返回
        if (trimmed.StartsWith("{") || trimmed.StartsWith("["))
        {
            return apiDocJsonOrPath;
        }
        
        // 检测是否为文件路径
        if (File.Exists(trimmed))
        {
            try
            {
                Console.WriteLine($"[调试] 检测到文件路径，正在读取: {trimmed}");
                var content = await File.ReadAllTextAsync(trimmed);
                Console.WriteLine($"[调试] 已读取文件，长度: {content.Length} 字符");
                
                // 验证是有效的 JSON
                if (string.IsNullOrWhiteSpace(content))
                {
                    return "{\"error\":\"文件内容为空\"}";
                }
                
                // 尝试解析验证
                try
                {
                    JsonDocument.Parse(content);
                }
                catch (JsonException ex)
                {
                    return $"{{\"error\":\"文件内容不是有效的 JSON: {ex.Message}\"}}";
                }
                
                return content;
            }
            catch (Exception ex)
            {
                return $"{{\"error\":\"读取文件失败: {ex.Message}\"}}";
            }
        }
        
        // 检测是否为 URL
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && 
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            try
            {
                Console.WriteLine($"[调试] 检测到 URL，正在下载: {trimmed}");
                using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                var content = await httpClient.GetStringAsync(uri);
                Console.WriteLine($"[调试] 已下载文档，长度: {content.Length} 字符");
                
                // 验证是有效的 JSON
                try
                {
                    JsonDocument.Parse(content);
                }
                catch (JsonException ex)
                {
                    return $"{{\"error\":\"下载的内容不是有效的 JSON: {ex.Message}\"}}";
                }
                
                return content;
            }
            catch (Exception ex)
            {
                return $"{{\"error\":\"下载 API 文档失败: {ex.Message}\"}}";
            }
        }
        
        // 既不是 JSON、也不是文件、也不是 URL
        return $"{{\"error\":\"无法识别的 API 文档输入。请提供：1) JSON 内容 2) 本地文件路径 3) HTTP URL。收到的内容: {trimmed.Substring(0, Math.Min(100, trimmed.Length))}...\"}}";
    }

    /// <summary>
    /// 构建包含完整字段定义的API文档（比 BuildSimplifiedApiDoc 更详细）
    /// </summary>
    private static string BuildDetailedApiDoc(string? apiDocJson)
    {
        if (string.IsNullOrWhiteSpace(apiDocJson))
        {
            return "无API文档";
        }

        try
        {
            var doc = JsonDocument.Parse(apiDocJson);
            var result = new System.Text.StringBuilder();
            
            // 基础信息
            if (doc.RootElement.TryGetProperty("baseUrl", out var baseUrl))
            {
                result.AppendLine($"基础URL: {baseUrl.GetString()}");
            }
            if (doc.RootElement.TryGetProperty("apiPathPrefix", out var prefix))
            {
                result.AppendLine($"路径前缀: {prefix.GetString()}");
            }
            
            result.AppendLine("\n=== API端点列表 ===\n");
            
            if (doc.RootElement.TryGetProperty("endpoints", out var endpoints))
            {
                var endpointIndex = 0;
                foreach (var ep in endpoints.EnumerateArray())
                {
                    endpointIndex++;
                    var method = ep.TryGetProperty("method", out var m) ? m.GetString() : "GET";
                    var path = ep.TryGetProperty("path", out var p) ? p.GetString() : "";
                    var summary = ep.TryGetProperty("summary", out var s) ? s.GetString() : "";
                    
                    result.AppendLine($"[{endpointIndex}] {method} {path}");
                    if (!string.IsNullOrEmpty(summary))
                    {
                        result.AppendLine($"    描述: {summary}");
                    }
                    
                    // 详细的参数信息
                    if (ep.TryGetProperty("parameters", out var parameters) && parameters.ValueKind == JsonValueKind.Array)
                    {
                        result.AppendLine("    参数:");
                        foreach (var param in parameters.EnumerateArray())
                        {
                            if (param.ValueKind != JsonValueKind.Object) continue;
                            var name = param.TryGetProperty("name", out var pn) ? pn.GetString() : "";
                            var location = param.TryGetProperty("in", out var pi) ? pi.GetString() : "query";
                            var type = param.TryGetProperty("type", out var pt) ? pt.GetString() : "string";
                            var required = param.TryGetProperty("required", out var pr) && pr.ValueKind == JsonValueKind.True;
                            var desc = param.TryGetProperty("description", out var pd) ? pd.GetString() : "";
                            
                            var requiredMark = required ? "*" : "";
                            result.AppendLine($"      - {name}{requiredMark} ({location}, {type}){(string.IsNullOrEmpty(desc) ? "" : $": {desc}")}");
                        }
                    }
                    
                    // 详细的请求体结构
                    if (ep.TryGetProperty("requestBodySchema", out var reqBodySchema))
                    {
                        result.AppendLine("    请求体:");
                        
                        // 优先显示 schema，包含字段类型信息
                        if (reqBodySchema.TryGetProperty("_schema", out var schema))
                        {
                            result.AppendLine("      结构:");
                            var schemaJson = JsonSerializer.Serialize(schema, new JsonSerializerOptions { WriteIndented = true });
                            foreach (var line in schemaJson.Split('\n'))
                            {
                                result.AppendLine($"        {line}");
                            }
                        }
                        
                        // 显示示例
                        if (reqBodySchema.TryGetProperty("_example", out var example))
                        {
                            result.AppendLine("      示例:");
                            var exampleJson = JsonSerializer.Serialize(example, new JsonSerializerOptions { WriteIndented = true });
                            foreach (var line in exampleJson.Split('\n'))
                            {
                                result.AppendLine($"        {line}");
                            }
                        }
                    }
                    
                    // 响应信息
                    if (ep.TryGetProperty("responseSchema", out var respSchema))
                    {
                        result.AppendLine("    响应体:");
                        if (respSchema.TryGetProperty("_schema", out var rSchema))
                        {
                            var schemaJson = JsonSerializer.Serialize(rSchema, new JsonSerializerOptions { WriteIndented = true });
                            foreach (var line in schemaJson.Split('\n'))
                            {
                                result.AppendLine($"      {line}");
                            }
                        }
                    }
                    
                    result.AppendLine();
                }
            }
            
            return result.ToString();
        }
        catch
        {
            return "API文档解析失败";
        }
    }

    /// <summary>
    /// 从结果中提取 JSON 并移除注释
    /// </summary>
    private static string ExtractJsonFromResult(string text)
    {
        text = text.Trim();
        
        // 先提取 JSON 部分
        string jsonText;
        if (text.StartsWith("{") || text.StartsWith("["))
        {
            jsonText = text;
        }
        else
        {
            var jsonStart = text.IndexOf("{");
            var jsonEnd = text.LastIndexOf("}");
            if (jsonStart >= 0 && jsonEnd > jsonStart)
            {
                jsonText = text.Substring(jsonStart, jsonEnd - jsonStart + 1);
            }
            else
            {
                // 尝试提取数组
                jsonStart = text.IndexOf("[");
                jsonEnd = text.LastIndexOf("]");
                if (jsonStart >= 0 && jsonEnd > jsonStart)
                {
                    jsonText = text.Substring(jsonStart, jsonEnd - jsonStart + 1);
                }
                else
                {
                    return text;
                }
            }
        }
        
        // 移除注释
        return RemoveJsonComments(jsonText);
    }

    /// <summary>
    /// 移除 JSON 字符串中的注释（// 单行注释和 /* */ 多行注释）
    /// </summary>
    private static string RemoveJsonComments(string json)
    {
        var result = new System.Text.StringBuilder();
        var inString = false;
        var escapeNext = false;
        var i = 0;

        while (i < json.Length)
        {
            var c = json[i];

            // 处理转义字符
            if (escapeNext)
            {
                result.Append(c);
                escapeNext = false;
                i++;
                continue;
            }

            if (c == '\\' && inString)
            {
                result.Append(c);
                escapeNext = true;
                i++;
                continue;
            }

            // 处理字符串边界
            if (c == '"')
            {
                result.Append(c);
                inString = !inString;
                i++;
                continue;
            }

            // 在字符串内不处理注释
            if (inString)
            {
                result.Append(c);
                i++;
                continue;
            }

            // 处理单行注释 //
            if (c == '/' && i + 1 < json.Length && json[i + 1] == '/')
            {
                // 跳到行末
                i += 2;
                while (i < json.Length && json[i] != '\n' && json[i] != '\r')
                {
                    i++;
                }
                // 保留换行符（如果有）
                if (i < json.Length && (json[i] == '\n' || json[i] == '\r'))
                {
                    if (json[i] == '\r' && i + 1 < json.Length && json[i + 1] == '\n')
                    {
                        i += 2; // 跳过 \r\n
                    }
                    else
                    {
                        i++; // 跳过 \n 或 \r
                    }
                }
                continue;
            }

            // 处理多行注释 /* */
            if (c == '/' && i + 1 < json.Length && json[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < json.Length && !(json[i] == '*' && json[i + 1] == '/'))
                {
                    i++;
                }
                if (i + 1 < json.Length)
                {
                    i += 2; // 跳过 */
                }
                continue;
            }

            result.Append(c);
            i++;
        }

        return result.ToString().Trim();
    }

    /// <summary>
    /// 缩进多行文本（辅助方法）
    /// </summary>
    private static string IndentLines(string text, string indent)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var lines = text.Split('\n');
        return string.Join('\n', lines.Select(line => indent + line));
    }

    private static string BuildSimplifiedApiDoc(string? apiDocJson, int maxEndpoints)
    {
        var simplifiedApiDoc = "端点描述:\n";
        if (string.IsNullOrWhiteSpace(apiDocJson))
        {
            return "仅提供接口列表";
        }

        try
        {
            var doc = JsonDocument.Parse(apiDocJson);
            var baseUrl = doc.RootElement.TryGetProperty("baseUrl", out var bu) ? bu.GetString() : null;
            var apiPathPrefix = doc.RootElement.TryGetProperty("apiPathPrefix", out var prefix) ? prefix.GetString() : null;

            if (!string.IsNullOrWhiteSpace(baseUrl))
            {
                simplifiedApiDoc = $"基础URL: {baseUrl}\n";
            }

            if (!string.IsNullOrWhiteSpace(apiPathPrefix))
            {
                simplifiedApiDoc += $"路径前缀: {apiPathPrefix}\n";
            }

            simplifiedApiDoc += "端点:\n";
            if (doc.RootElement.TryGetProperty("endpoints", out var endpoints))
            {
                foreach (var ep in endpoints.EnumerateArray().Take(maxEndpoints))
                {
                    var method = ep.TryGetProperty("method", out var m) ? m.GetString() : string.Empty;
                    var path = ep.TryGetProperty("path", out var p) ? p.GetString() : string.Empty;
                    var summary = ep.TryGetProperty("summary", out var s) ? $" - {s.GetString()}" : string.Empty;
                    
                    simplifiedApiDoc += $"{method} {path}{summary}\n";

                    if (ep.TryGetProperty("parameters", out var parameters) && parameters.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var param in parameters.EnumerateArray())
                        {
                            if (param.ValueKind != JsonValueKind.Object) continue;
                            var name = param.TryGetProperty("name", out var pn) ? pn.GetString() : "";
                            var location = param.TryGetProperty("in", out var pi) ? pi.GetString() : "query";
                            var type = param.TryGetProperty("type", out var pt) ? pt.GetString() : "string";
                            var required = param.TryGetProperty("required", out var pr) && pr.ValueKind == JsonValueKind.True ? "必填" : "可选";
                            if (!string.IsNullOrWhiteSpace(name))
                            {
                                simplifiedApiDoc += $"  参数: {name} ({location}, {type}, {required})\n";
                            }
                        }
                    }
                    
                    if (ep.TryGetProperty("requestBodySchema", out var reqBodySchema))
                    {
                        if (reqBodySchema.TryGetProperty("_schema", out var schema))
                        {
                            var schemaJson = JsonSerializer.Serialize(schema, new JsonSerializerOptions { WriteIndented = true });
                            simplifiedApiDoc += $"  请求体结构:\n{IndentLines(schemaJson, "    ")}\n";
                        }
                        if (reqBodySchema.TryGetProperty("_example", out var example))
                        {
                            var exampleJson = JsonSerializer.Serialize(example, new JsonSerializerOptions { WriteIndented = true });
                            simplifiedApiDoc += $"  请求体示例:\n{IndentLines(exampleJson, "    ")}\n";
                        }
                    }
                }
            }

            if (simplifiedApiDoc.Trim() == "端点:" || simplifiedApiDoc.Trim() == "端点描述:")
            {
                simplifiedApiDoc = "仅提供接口列表";
            }
        }
        catch
        {
            simplifiedApiDoc = "仅提供接口列表";
        }

        return simplifiedApiDoc;
    }
}
