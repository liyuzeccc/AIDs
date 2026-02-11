using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AIDs.Shared.Shared.Mcp;
using AIDs.Shared.Shared.Models;
using Microsoft.SemanticKernel;

namespace AIDs.Shared.Testing.Plugins;

/// <summary>
/// 优化的测试规划插件生成插件 - 遵循 TEST_PLAN_GENERATION_WORKFLOW.md v3 流程
/// 
/// 关键步骤：
/// 1. 阶段1: LLM 生成大纲，等待用户确认；
/// 2. 阶段2: 确认后 Schema 获取测试步骤，由 LLM 确；
/// 3. 阶段3: LLM 精化测试步骤；
/// 4. 阶段4: 确认后 JSON 装配测试计划，由 LLM 确；
/// </summary>
public sealed class OptimizedTestPlannerPlugin
{
    private readonly Kernel _kernel;
    private readonly IMcpClientResolver? _mcpClientResolver;
    
    // 缓存当前会话的大纲和 Schema
    private TestPlanOutline? _currentOutline;
    private List<StepSchema>? _currentSchemas;

    // 日志前缀
    private const string LogPrefix = "[OptimizedPlanner]";

    public OptimizedTestPlannerPlugin(Kernel kernel) : this(kernel, null)
    {
    }

    public OptimizedTestPlannerPlugin(Kernel kernel, IMcpClientResolver? mcpClientResolver)
    {
        _kernel = kernel;
        _mcpClientResolver = mcpClientResolver;
        Log("插件已初始化", $"MCP解析器: {(mcpClientResolver != null ? "已注入" : "未注入")}");
    }

    /// <summary>
    /// 统一日志方法
    /// </summary>
    private static void Log(string stage, string message)
    {
        var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
        Console.WriteLine($"{LogPrefix} [{timestamp}] [{stage}] {message}");
    }

    #region 阶段1: LLM 生成测试计划大纲

    /// <summary>
    /// 阶段1: 生成测试计划大纲（供用户确认）
    /// </summary>
    [KernelFunction, Description("生成测试计划大纲，供用户确认后再生成详细计划。返回可读的表格格式，不是JSON。")]
    public async Task<string> GenerateTestPlanOutline(
        [Description("用户需求描述")] string requirement,
        [Description("API 文档 JSON 内容")] string apiDocJson,
        [Description("澄清的信息 JSON")] string? clarifiedInfoJson = null)
    {
        Log("阶段1", "========== 开始生成测试计划大纲 ==========");
        Log("阶段1", $"用户需求: {requirement}");
        Log("阶段1", $"API文档长度: {apiDocJson?.Length ?? 0} 字符");
        Log("阶段1", $"澄清信息: {clarifiedInfoJson ?? "(无)"}");
        
        // 解析 API 文档
        Log("阶段1", "正在解析 API 文档...");
        apiDocJson = await ResolveApiDocContent(apiDocJson);
        if (apiDocJson.StartsWith("{\"error\""))
        {
            Log("阶段1", $"? API文档解析失败: {apiDocJson}");
            return apiDocJson;
        }
        Log("阶段1", $"API文档解析成功，长度: {apiDocJson.Length} 字符");

        try
        {
            // 解析 API 文档获取端点列表
            var apiInfo = ParseApiDocument(apiDocJson);
            Log("阶段1", $"解析到 {apiInfo.Endpoints.Count} 个端点");
            Log("阶段1", $"BaseUrl: {apiInfo.BaseUrl}");
            
            if (apiInfo.Endpoints.Count == 0)
            {
                Log("阶段1", "? API 文档中未找到任何端点");
                return "? API 文档中未找到任何端点，请检查文档格式。";
            }

            // 构建简化的端点列表（仅 Method + Path + Summary）
            var endpointList = BuildSimplifiedEndpointList(apiInfo.Endpoints);
            Log("阶段1", $"端点列表已构建，前5个:\n{string.Join("\n", endpointList.Split('\n').Take(5))}...");
            
            // 构建 MCP 服务列表
            var mcpServicesList = BuildMcpServicesList();
            Log("阶段1", $"MCP服务列表: {(string.IsNullOrEmpty(mcpServicesList) ? "(无)" : mcpServicesList)}");
            
            var clarifiedSection = !string.IsNullOrEmpty(clarifiedInfoJson) 
                ? $"\n补充信息：{clarifiedInfoJson}" 
                : "";

            // 极简 Prompt
            var prompt = $@"
你是 API 测试专家。根据用户需求，从 API 端点列表中选择需要的接口，按调用顺序排列。

用户需求：{requirement}
{clarifiedSection}

API 端点列表：
{endpointList}
{mcpServicesList}

任务：生成测试计划大纲，包含步骤编号、类型、描述、接口信息、变量传递。

输出 JSON（不含注释，不要输出其他内容）:
{{
  ""outline"": [
    {{
      ""stepNumber"": 1,
      ""stepType"": ""http"",
      ""description"": ""用户登录获取token"",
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
  ],
  ""variableFlow"": ""步骤1提取token → 步骤2使用token""
}}

规则：
- stepType 为 ""http"" 或 ""mcp""
- MCP 步骤需包含 mcpServiceName 和 mcpToolName
- 如需认证，登录接口应在最前
- path 必须是上方端点列表中存在的路径
- 仅输出纯 JSON，不要有任何其他文字
";

            Log("阶段1", "正在调用 LLM 生成大纲...");
            Log("阶段1", $"Prompt 长度: {prompt.Length} 字符");

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(100));
            var result = await _kernel.InvokePromptAsync(prompt, new KernelArguments(), cancellationToken: cts.Token);
            var rawResult = result.ToString();
            Log("阶段1", $"LLM 原始返回长度: {rawResult.Length} 字符");
            Log("阶段1", $"LLM 原始返回内容:\n{rawResult}");
            
            var outlineJson = ExtractJsonFromResult(rawResult);
            Log("阶段1", $"提取的 JSON 长度: {outlineJson.Length} 字符");
            Log("阶段1", $"提取的 JSON:\n{outlineJson}");
            
            // 解析并缓存大纲
            _currentOutline = ParseOutline(outlineJson, apiInfo);
            _currentOutline.Requirement = requirement;
            Log("阶段1", $"大纲解析成功，共 {_currentOutline.Steps.Count} 个步骤");
            foreach (var step in _currentOutline.Steps)
            {
                Log("阶段1", $"  步骤{step.StepNumber}: {step.StepType} {step.Method} {step.Path} - {step.Description}");
            }
            
            // 只返回可读的大纲格式（不含任何 JSON）
            var formattedOutline = FormatOutlineForUser(_currentOutline, requirement);
            Log("阶段1", "========== 大纲生成完成 ==========");
            Log("阶段1", $"返回内容类型: 可读表格格式");
            Log("阶段1", $"返回内容长度: {formattedOutline.Length} 字符");
            
            return formattedOutline;
        }
        catch (OperationCanceledException)
        {
            Log("阶段1", "? 大纲生成超时");
            return "? 大纲生成超时，请稍后重试。";
        }
        catch (Exception ex)
        {
            Log("阶段1", $"? 大纲生成异常: {ex.Message}");
            Log("阶段1", $"异常堆栈: {ex.StackTrace}");
            return $"? 大纲生成失败: {ex.Message}";
        }
    }

    #endregion

    #region 阶段2: 确定性 Schema 提取 + 阶段3: LLM 填充 + 阶段4: 组装

    /// <summary>
    /// 用户确认大纲后，执行阶段2-4生成完整测试计划
    /// </summary>
    [KernelFunction, Description("用户确认大纲后，生成完整的测试计划")]
    public async Task<string> GenerateTestPlanFromOutline(
        [Description("API 文档 JSON 内容")] string apiDocJson,
        [Description("澄清的信息 JSON")] string? clarifiedInfoJson = null)
    {
        Log("阶段2-4", "========== 开始生成完整测试计划 ==========");
        Log("阶段2-4", $"当前缓存大纲: {(_currentOutline != null ? $"存在，{_currentOutline.Steps.Count}步" : "不存在")}");

        if (_currentOutline == null)
        {
            Log("阶段2-4", "? 大纲缓存为空，请先调用 GenerateTestPlanOutline");
            return "{\"error\":\"请先生成测试计划大纲\"}";
        }

        // 解析 API 文档
        Log("阶段2", "正在解析 API 文档...");
        apiDocJson = await ResolveApiDocContent(apiDocJson);
        if (apiDocJson.StartsWith("{\"error\""))
        {
            Log("阶段2", $"? API文档解析失败: {apiDocJson}");
            return apiDocJson;
        }

        try
        {
            var apiInfo = ParseApiDocument(apiDocJson);
            Log("阶段2", $"API文档解析成功，{apiInfo.Endpoints.Count} 个端点");

            // ═══════════════════════════════════════════════════════════════
            // 阶段2: 确定性 Schema 提取（纯代码，无 LLM）
            // ═══════════════════════════════════════════════════════════════
            Log("阶段2", "========== Schema 提取开始 ==========");
            
            _currentSchemas = ExtractSchemas(_currentOutline, apiInfo);
            Log("阶段2", $"Schema 提取完成，共 {_currentSchemas.Count} 个");
            
            foreach (var schema in _currentSchemas)
            {
                Log("阶段2", $"  步骤{schema.StepNumber}: {schema.Method} {schema.Path}");
                Log("阶段2", $"    有效: {schema.IsValid}, 错误: {schema.ValidationError ?? "(无)"}");
                Log("阶段2", $"    RequestBodySchema: {(string.IsNullOrEmpty(schema.RequestBodySchema) ? "(无)" : $"{schema.RequestBodySchema.Length}字符")}");
                Log("阶段2", $"    RequestBodyExample: {(string.IsNullOrEmpty(schema.RequestBodyExample) ? "(无)" : $"{schema.RequestBodyExample.Length}字符")}");
            }
            
            // 验证 Schema 提取结果
            var validationErrors = ValidateSchemas(_currentSchemas);
            if (validationErrors.Count > 0)
            {
                Log("阶段2", $"? Schema 验证失败，{validationErrors.Count} 个错误:");
                foreach (var err in validationErrors)
                    Log("阶段2", $"  - {err}");
                    
                return JsonSerializer.Serialize(new
                {
                    error = "Schema 提取验证失败",
                    issues = validationErrors
                });
            }
            Log("阶段2", "? Schema 骜证通过");

            // ═══════════════════════════════════════════════════════════════
            // 阶段3: LLM 填充测试数据
            // ═══════════════════════════════════════════════════════════════
            Log("阶段3", "========== LLM 填充测试数据开始 ==========");
            
            var testDataJson = await FillTestDataWithLLM(_currentOutline, _currentSchemas, clarifiedInfoJson);
            Log("阶段3", $"LLM 返回测试数据长度: {testDataJson.Length} 字符");
            Log("阶段3", $"LLM 返回测试数据:\n{testDataJson}");
            
            if (testDataJson.StartsWith("{\"error\""))
            {
                Log("阶段3", $"? 测试数据生成失败: {testDataJson}");
                return testDataJson;
            }
            Log("阶段3", "? 测试数据生成成功");

            // ═══════════════════════════════════════════════════════════════
            // 阶段4: 确定性 JSON 组装（纯代码，无 LLM）
            // ═══════════════════════════════════════════════════════════════
            Log("阶段4", "========== JSON 组装开始 ==========");
            
            var testPlan = AssembleTestPlan(_currentOutline, _currentSchemas, testDataJson, apiInfo);
            var finalJson = JsonSerializer.Serialize(testPlan, new JsonSerializerOptions { WriteIndented = true });
            
            Log("阶段4", $"最终测试计划 JSON 长度: {finalJson.Length} 字符");
            Log("阶段4", $"最终测试计划:\n{finalJson}");
            
            // 清理缓存
            Log("阶段4", "清理缓存...");
            _currentOutline = null;
            _currentSchemas = null;
            
            Log("阶段4", "========== 测试计划生成完成 ==========");
            return finalJson;
        }
        catch (Exception ex)
        {
            Log("阶段2-4", $"? 生成异常: {ex.Message}");
            Log("阶段2-4", $"异常堆栈: {ex.StackTrace}");
            return $"{{\"error\":\"测试计划生成失败: {ex.Message}\"}}";
        }
    }

    #endregion

    #region 阶段2: Schema 提取逻辑

    /// <summary>
    /// 从 API 文档和 MCP 服务提取 Schema（纯代码，无 LLM）
    /// </summary>
    private List<StepSchema> ExtractSchemas(TestPlanOutline outline, ApiDocInfo apiInfo)
    {
        var schemas = new List<StepSchema>();

        foreach (var step in outline.Steps)
        {
            var schema = new StepSchema
            {
                StepNumber = step.StepNumber,
                StepType = step.StepType,
                Description = step.Description
            };

            if (step.StepType == "http")
            {
                // 从 API 文档中按 Path + Method 精确匹配
                var endpoint = apiInfo.Endpoints.FirstOrDefault(e =>
                    string.Equals(e.Path, step.Path, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(e.Method, step.Method, StringComparison.OrdinalIgnoreCase));

                if (endpoint != null)
                {
                    schema.Method = endpoint.Method;
                    schema.Path = endpoint.Path;
                    schema.Parameters = endpoint.Parameters;
                    schema.RequestBodySchema = endpoint.RequestBodySchema;
                    schema.RequestBodyExample = endpoint.RequestBodyExample;
                    schema.ResponseSchema = endpoint.ResponseSchema;
                    schema.IsValid = true;
                }
                else
                {
                    schema.Method = step.Method;
                    schema.Path = step.Path;
                    schema.IsValid = false;
                    schema.ValidationError = $"端点不存在: {step.Method} {step.Path}";
                }
            }
            else if (step.StepType == "mcp")
            {
                // 从 MCP 服务获取工具 Schema
                if (_mcpClientResolver != null && 
                    !string.IsNullOrEmpty(step.McpServiceName) &&
                    _mcpClientResolver.HasService(step.McpServiceName))
                {
                    var mcpClient = _mcpClientResolver.GetMcpClient(step.McpServiceName);
                    if (mcpClient != null)
                    {
                        schema.McpServiceName = step.McpServiceName;
                        schema.McpToolName = step.McpToolName;
                        schema.IsValid = true;
                    }
                    else
                    {
                        schema.IsValid = false;
                        schema.ValidationError = $"MCP 服务连接失败: {step.McpServiceName}";
                    }
                }
                else
                {
                    schema.IsValid = false;
                    schema.ValidationError = $"MCP 服务不存在: {step.McpServiceName}";
                }
            }

            schema.ExtractVariables = step.ExtractVariables;
            schema.UsesVariables = step.UsesVariables;
            schemas.Add(schema);
        }

        return schemas;
    }

    /// <summary>
    /// 验证 Schema 提取结果
    /// </summary>
    private List<string> ValidateSchemas(List<StepSchema> schemas)
    {
        var errors = new List<string>();

        foreach (var schema in schemas)
        {
            if (!schema.IsValid && !string.IsNullOrEmpty(schema.ValidationError))
            {
                errors.Add($"步骤 {schema.StepNumber}: {schema.ValidationError}");
            }
        }

        return errors;
    }

    #endregion

    #region 阶段3: LLM 填充测试数据

    /// <summary>
    /// 使用 LLM 填充测试数据
    /// </summary>
    private async Task<string> FillTestDataWithLLM(
        TestPlanOutline outline,
        List<StepSchema> schemas,
        string? clarifiedInfoJson)
    {
        Log("阶段3", "构建 Schema 信息...");
        
        // 构建 Schema 信息（仅传选中端点的）
        var schemaInfo = new StringBuilder();
        foreach (var schema in schemas)
        {
            schemaInfo.AppendLine($"步骤{schema.StepNumber}: {schema.StepType.ToUpper()} - {schema.Description}");
            
            if (schema.StepType == "http")
            {
                schemaInfo.AppendLine($"  接口: {schema.Method} {schema.Path}");
                
                if (schema.Parameters?.Count > 0)
                {
                    schemaInfo.AppendLine("  参数:");
                    foreach (var param in schema.Parameters)
                        schemaInfo.AppendLine($"    - {param.Name} ({param.In}, {param.Type}, {(param.Required ? "必填" : "可选")})");
                }
                
                if (!string.IsNullOrEmpty(schema.RequestBodySchema))
                    schemaInfo.AppendLine($"  请求体Schema: {schema.RequestBodySchema}");
                else if (!string.IsNullOrEmpty(schema.RequestBodyExample))
                    schemaInfo.AppendLine($"  请求体示例: {schema.RequestBodyExample}");
            }
            else if (schema.StepType == "mcp")
            {
                schemaInfo.AppendLine($"  MCP服务: {schema.McpServiceName}");
                schemaInfo.AppendLine($"  工具: {schema.McpToolName}");
            }
            
            if (schema.ExtractVariables?.Count > 0)
                schemaInfo.AppendLine($"  提取变量: {string.Join(", ", schema.ExtractVariables)}");
            if (schema.UsesVariables?.Count > 0)
                schemaInfo.AppendLine($"  使用变量: {string.Join(", ", schema.UsesVariables)}（使用 $变量名$ 格式）");
            
            schemaInfo.AppendLine();
        }

        Log("阶段3", $"Schema 信息:\n{schemaInfo}");

        var clarifiedSection = !string.IsNullOrEmpty(clarifiedInfoJson)
            ? $"\n补充信息：{clarifiedInfoJson}"
            : "";

        var prompt = $@"
你是测试数据生成专家。根据 Schema 为每个步骤生成测试数据。

需求上下文：{outline.Requirement}
{clarifiedSection}

步骤 Schema：
{schemaInfo}

任务：为每个步骤生成具体的测试数据值。

输出 JSON（不含注释，不要输出其他内容）:
{{
  ""steps"": [
    {{
      ""stepNumber"": 1,
      ""testData"": {{""username"": ""testuser"", ""password"": ""test123""}},
      ""headers"": {{}},
      ""extractVars"": [{{""name"": ""token"", ""path"": ""data.token""}}]
    }},
    {{
      ""stepNumber"": 2,
      ""testData"": null,
      ""headers"": {{""Authorization"": ""Bearer $token$""}},
      ""extractVars"": []
    }}
  ]
}}

规则：
- testData 对应 requestBody 的内容
- 使用 $变量名$ 格式引用前序步骤提取的变量（如 $token$）
- extractVars 中的 path 是响应 JSON 的路径
- 仅输出纯 JSON
";

        Log("阶段3", $"Prompt 长度: {prompt.Length} 字符");
        Log("阶段3", "正在调用 LLM...");

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(100));
            var result = await _kernel.InvokePromptAsync(prompt, new KernelArguments(), cancellationToken: cts.Token);
            var rawResult = result.ToString();
            Log("阶段3", $"LLM 原始返回长度: {rawResult.Length} 字符");
            Log("阶段3", $"LLM 原始返回:\n{rawResult}");
            
            var extractedJson = ExtractJsonFromResult(rawResult);
            Log("阶段3", $"提取的 JSON 长度: {extractedJson.Length} 字符");
            
            return extractedJson;
        }
        catch (OperationCanceledException)
        {
            Log("阶段3", "? LLM 调用超时");
            return "{\"error\":\"测试数据生成超时\"}";
        }
        catch (Exception ex)
        {
            Log("阶段3", $"? LLM 调用异常: {ex.Message}");
            return $"{{\"error\":\"测试数据生成失败: {ex.Message}\"}}";
        }
    }

    #endregion

    #region 阶段4: 确定性 JSON 组装

    /// <summary>
    /// 组装最终的测试计划 JSON（纯代码，无 LLM）
    /// </summary>
    private object AssembleTestPlan(
        TestPlanOutline outline,
        List<StepSchema> schemas,
        string testDataJson,
        ApiDocInfo apiInfo)
    {
        Log("阶段4", "开始解析测试数据 JSON...");
        
        var steps = new List<object>();
        
        // 解析 LLM 生成的测试数据
        var testDataMap = new Dictionary<int, TestDataItem>();
        try
        {
            var testDataDoc = JsonDocument.Parse(testDataJson);
            if (testDataDoc.RootElement.TryGetProperty("steps", out var stepsArray))
            {
                foreach (var stepData in stepsArray.EnumerateArray())
                {
                    var stepNumber = stepData.TryGetProperty("stepNumber", out var sn) ? sn.GetInt32() : 0;
                    testDataMap[stepNumber] = new TestDataItem
                    {
                        TestData = stepData.TryGetProperty("testData", out var td) ? td : default,
                        Headers = stepData.TryGetProperty("headers", out var h) ? h : default,
                        ExtractVars = stepData.TryGetProperty("extractVars", out var ev) ? ev : default
                    };
                    Log("阶段4", $"  解析步骤{stepNumber}测试数据: testData={td.ValueKind}, headers={h.ValueKind}, extractVars={ev.ValueKind}");
                }
            }
            Log("阶段4", $"测试数据解析完成，共 {testDataMap.Count} 个步骤");
        }
        catch (Exception ex)
        {
            Log("阶段4", $"? 测试数据 JSON 解析失败: {ex.Message}");
        }

        // 组装每个步骤
        Log("阶段4", "开始组装步骤...");
        foreach (var schema in schemas)
        {
            var hasTestData = testDataMap.TryGetValue(schema.StepNumber, out var testData);
            Log("阶段4", $"  组装步骤{schema.StepNumber}: {schema.StepType} {schema.Method} {schema.Path}, hasTestData={hasTestData}");

            if (schema.StepType == "http")
            {
                var step = new Dictionary<string, object?>
                {
                    ["stepNumber"] = schema.StepNumber,
                    ["stepType"] = "http",
                    ["description"] = schema.Description,
                    ["method"] = schema.Method,
                    ["url"] = schema.Path
                };

                // Headers
                if (hasTestData && testData.Headers.ValueKind == JsonValueKind.Object)
                {
                    var headers = new Dictionary<string, string>();
                    foreach (var prop in testData.Headers.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.String)
                            headers[prop.Name] = prop.Value.GetString() ?? "";
                    }
                    if (headers.Count > 0)
                    {
                        step["headers"] = headers;
                        Log("阶段4", $"    添加 headers: {headers.Count} 个");
                    }
                }

                // RequestBody
                if (hasTestData && testData.TestData.ValueKind == JsonValueKind.Object)
                {
                    step["requestBody"] = JsonSerializer.Deserialize<object>(testData.TestData.GetRawText());
                    Log("阶段4", $"    添加 requestBody: {testData.TestData.GetRawText().Length} 字符");
                }

                // Assertion
                if (ShouldAssertIsSucceeded(schema))
                {
                    step["assertion"] = new
                    {
                        expectedStatusCode = 200,
                        expectedFields = new Dictionary<string, object>
                        {
                            ["isSucceeded"] = "true"
                        }
                    };
                }
                else
                {
                    step["assertion"] = new { expectedStatusCode = 200 };
                }

                // VariableExtractions
                if (hasTestData && testData.ExtractVars.ValueKind == JsonValueKind.Array)
                {
                    var extractions = new List<object>();
                    foreach (var ev in testData.ExtractVars.EnumerateArray())
                    {
                        var name = ev.TryGetProperty("name", out var n) ? n.GetString() : "";
                        var path = ev.TryGetProperty("path", out var p) ? p.GetString() : "";
                        if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(path))
                        {
                            extractions.Add(new { variableName = name, jsonPath = path });
                        }
                    }
                    if (extractions.Count > 0)
                    {
                        step["variableExtractions"] = extractions;
                        Log("阶段4", $"    添加 variableExtractions: {extractions.Count} 个");
                    }
                }

                steps.Add(step);
            }
            else if (schema.StepType == "mcp")
            {
                var step = new Dictionary<string, object?>
                {
                    ["stepNumber"] = schema.StepNumber,
                    ["stepType"] = "mcp",
                    ["description"] = schema.Description,
                    ["mcpServiceName"] = schema.McpServiceName,
                    ["mcpToolName"] = schema.McpToolName
                };

                // MCP 工具参数
                if (hasTestData && testData.TestData.ValueKind == JsonValueKind.Object)
                {
                    step["mcpToolArguments"] = JsonSerializer.Deserialize<object>(testData.TestData.GetRawText());
                    Log("阶段4", $"    添加 mcpToolArguments: {testData.TestData.GetRawText().Length} 字符");
                }

                // VariableExtractions
                if (hasTestData && testData.ExtractVars.ValueKind == JsonValueKind.Array)
                {
                    var extractions = new List<object>();
                    foreach (var ev in testData.ExtractVars.EnumerateArray())
                    {
                        var name = ev.TryGetProperty("name", out var n) ? n.GetString() : "";
                        var path = ev.TryGetProperty("path", out var p) ? p.GetString() : "";
                        if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(path))
                        {
                            extractions.Add(new { variableName = name, jsonPath = path });
                        }
                    }
                    if (extractions.Count > 0)
                    {
                        step["variableExtractions"] = extractions;
                        Log("阶段4", $"    添加 variableExtractions: {extractions.Count} 个");
                    }
                }

                steps.Add(step);
            }
        }

        Log("阶段4", $"步骤组装完成，共 {steps.Count} 个步骤");

        var result = new
        {
            name = $"测试计划 - {outline.Requirement.Substring(0, Math.Min(30, outline.Requirement.Length))}",
            description = outline.Requirement,
            baseUrl = apiInfo.BaseUrl,
            apiPathPrefix = apiInfo.ApiPathPrefix,
            steps
        };

        Log("阶段4", $"测试计划组装完成: name={result.name}, baseUrl={result.baseUrl}");

        return result;
    }

    private static bool ShouldAssertIsSucceeded(StepSchema schema)
    {
        if (string.IsNullOrWhiteSpace(schema.ResponseSchema))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(schema.ResponseSchema);
            return ContainsIsSucceeded(doc.RootElement);
        }
        catch
        {
            return false;
        }
    }

    private static bool ContainsIsSucceeded(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return false;

        if (element.TryGetProperty("properties", out var properties) &&
            properties.ValueKind == JsonValueKind.Object &&
            properties.TryGetProperty("isSucceeded", out _))
        {
            return true;
        }

        if (element.TryGetProperty("allOf", out var allOf) && allOf.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in allOf.EnumerateArray())
                if (ContainsIsSucceeded(item)) return true;
        }

        if (element.TryGetProperty("anyOf", out var anyOf) && anyOf.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in anyOf.EnumerateArray())
                if (ContainsIsSucceeded(item)) return true;
        }

        if (element.TryGetProperty("oneOf", out var oneOf) && oneOf.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in oneOf.EnumerateArray())
                if (ContainsIsSucceeded(item)) return true;
        }

        return false;
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 解析 API 文档输入（支持 JSON/文件路径/URL）
    /// </summary>
    private static async Task<string> ResolveApiDocContent(string apiDocJsonOrPath)
    {
        if (string.IsNullOrWhiteSpace(apiDocJsonOrPath))
            return "{\"error\":\"API 文档内容为空\"}";

        var trimmed = apiDocJsonOrPath.Trim();

        // 如果已经是 JSON 格式，直接返回
        if (trimmed.StartsWith("{") || trimmed.StartsWith("["))
            return apiDocJsonOrPath;

        // 检测是否为文件路径
        if (File.Exists(trimmed))
        {
            try
            {
                var content = await File.ReadAllTextAsync(trimmed);
                JsonDocument.Parse(content); // 验证 JSON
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
                using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                var content = await httpClient.GetStringAsync(uri);
                JsonDocument.Parse(content); // 验证 JSON
                return content;
            }
            catch (Exception ex)
            {
                return $"{{\"error\":\"下载 API 文档失败: {ex.Message}\"}}";
            }
        }

        return $"{{\"error\":\"无法识别的 API 文档输入\"}}";
    }

    /// <summary>
    /// 解析 API 文档（支持自定义格式和 OpenAPI 3.0 格式）
    /// </summary>
    private ApiDocInfo ParseApiDocument(string apiDocJson)
    {
        var info = new ApiDocInfo();

        try
        {
            var doc = JsonDocument.Parse(apiDocJson);

            // 检测是否为 OpenAPI 格式
            if (doc.RootElement.TryGetProperty("openapi", out _) || doc.RootElement.TryGetProperty("swagger", out _))
            {
                return ParseOpenApiDocument(doc, info);
            }

            // 原有的自定义格式解析
            if (doc.RootElement.TryGetProperty("baseUrl", out var bu))
                info.BaseUrl = bu.GetString() ?? "";
            if (doc.RootElement.TryGetProperty("apiPathPrefix", out var prefix))
                info.ApiPathPrefix = prefix.GetString() ?? "";

            if (!doc.RootElement.TryGetProperty("endpoints", out var endpoints))
                return info;

            foreach (var ep in endpoints.EnumerateArray())
            {
                var endpoint = new EndpointInfo
                {
                    Method = ep.TryGetProperty("method", out var m) ? m.GetString()?.ToUpperInvariant() ?? "GET" : "GET",
                    Path = ep.TryGetProperty("path", out var p) ? p.GetString() ?? "" : "",
                    Summary = ep.TryGetProperty("summary", out var s) ? s.GetString() ?? "" : ""
                };

                // 提取参数
                if (ep.TryGetProperty("parameters", out var parameters) && parameters.ValueKind == JsonValueKind.Array)
                {
                    foreach (var param in parameters.EnumerateArray())
                    {
                        if (param.ValueKind != JsonValueKind.Object) continue;
                        endpoint.Parameters.Add(new ParamInfo
                        {
                            Name = param.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                            In = param.TryGetProperty("in", out var i) ? i.GetString() ?? "query" : "query",
                            Type = param.TryGetProperty("type", out var t) ? t.GetString() ?? "string" : "string",
                            Required = param.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.True
                        });
                    }
                }

                // 提取请求体 Schema
                if (ep.TryGetProperty("requestBodySchema", out var reqBody))
                {
                    if (reqBody.TryGetProperty("_schema", out var schema))
                        endpoint.RequestBodySchema = schema.GetRawText();
                    if (reqBody.TryGetProperty("_example", out var example))
                        endpoint.RequestBodyExample = example.GetRawText();
                }

                // 提取响应 Schema
                if (ep.TryGetProperty("responseSchema", out var respBody))
                {
                    if (respBody.TryGetProperty("_schema", out var schema))
                        endpoint.ResponseSchema = schema.GetRawText();
                }

                info.Endpoints.Add(endpoint);
            }
        }
        catch { }

        return info;
    }

    /// <summary>
    /// 解析 OpenAPI 3.0/Swagger 2.0 格式文档
    /// </summary>
    private ApiDocInfo ParseOpenApiDocument(JsonDocument doc, ApiDocInfo info)
    {
        var root = doc.RootElement;

        // 提取 baseUrl（从 servers 或 host+basePath）
        if (root.TryGetProperty("servers", out var servers) && servers.ValueKind == JsonValueKind.Array)
        {
            var firstServer = servers.EnumerateArray().FirstOrDefault();
            if (firstServer.ValueKind == JsonValueKind.Object && firstServer.TryGetProperty("url", out var url))
            {
                info.BaseUrl = url.GetString() ?? "";
            }
        }
        else if (root.TryGetProperty("host", out var host))
        {
            // Swagger 2.0 格式
            var scheme = "https";
            if (root.TryGetProperty("schemes", out var schemes) && schemes.ValueKind == JsonValueKind.Array)
            {
                var first = schemes.EnumerateArray().FirstOrDefault();
                if (first.ValueKind == JsonValueKind.String)
                    scheme = first.GetString() ?? "https";
            }
            var basePath = root.TryGetProperty("basePath", out var bp) ? bp.GetString() ?? "" : "";
            info.BaseUrl = $"{scheme}://{host.GetString()}{basePath}";
        }

        // 解析 paths
        if (!root.TryGetProperty("paths", out var paths))
            return info;

        foreach (var pathProp in paths.EnumerateObject())
        {
            var path = pathProp.Name;

            foreach (var methodProp in pathProp.Value.EnumerateObject())
            {
                var method = methodProp.Name.ToUpperInvariant();
                
                // 跳过非 HTTP 方法属性（如 parameters, summary 等路径级别属性）
                if (!IsHttpMethod(method)) continue;

                var operation = methodProp.Value;

                var endpoint = new EndpointInfo
                {
                    Method = method,
                    Path = path,
                    Summary = operation.TryGetProperty("summary", out var s) ? s.GetString() ?? "" : "",
                };

                // 提取 operationId 作为备用描述
                if (string.IsNullOrEmpty(endpoint.Summary) && operation.TryGetProperty("operationId", out var opId))
                {
                    endpoint.Summary = opId.GetString() ?? "";
                }

                // 提取 description
                if (operation.TryGetProperty("description", out var desc))
                {
                    var descStr = desc.GetString() ?? "";
                    if (!string.IsNullOrEmpty(descStr) && string.IsNullOrEmpty(endpoint.Summary))
                    {
                        endpoint.Summary = descStr.Length > 100 ? descStr[..100] + "..." : descStr;
                    }
                }

                // 提取参数（path/query/header）
                if (operation.TryGetProperty("parameters", out var parameters) && parameters.ValueKind == JsonValueKind.Array)
                {
                    foreach (var param in parameters.EnumerateArray())
                    {
                        if (param.ValueKind != JsonValueKind.Object) continue;
                        
                        var paramType = "string";
                        if (param.TryGetProperty("schema", out var paramSchema) && paramSchema.TryGetProperty("type", out var pt))
                        {
                            paramType = pt.GetString() ?? "string";
                        }
                        else if (param.TryGetProperty("type", out var t))
                        {
                            paramType = t.GetString() ?? "string";
                        }

                        endpoint.Parameters.Add(new ParamInfo
                        {
                            Name = param.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                            In = param.TryGetProperty("in", out var i) ? i.GetString() ?? "query" : "query",
                            Type = paramType,
                            Required = param.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.True
                        });
                    }
                }

                // 提取请求体 Schema（OpenAPI 3.0）
                if (operation.TryGetProperty("requestBody", out var requestBody))
                {
                    if (requestBody.TryGetProperty("content", out var content))
                    {
                        // 优先 application/json
                        JsonElement? schemaElement = null;
                        if (content.TryGetProperty("application/json", out var jsonContent))
                        {
                            if (jsonContent.TryGetProperty("schema", out var js))
                                schemaElement = js;
                        }
                        else
                        {
                            // 尝试第一个 content type
                            var firstContent = content.EnumerateObject().FirstOrDefault();
                            if (firstContent.Value.ValueKind == JsonValueKind.Object && 
                                firstContent.Value.TryGetProperty("schema", out var fs))
                            {
                                schemaElement = fs;
                            }
                        }

                        if (schemaElement.HasValue)
                        {
                            endpoint.RequestBodySchema = schemaElement.Value.GetRawText();
                        }
                    }
                }

                // 提取响应 Schema
                if (operation.TryGetProperty("responses", out var responses))
                {
                    // 优先 200，然后 201，然后第一个 2xx
                    JsonElement? responseElement = null;
                    if (responses.TryGetProperty("200", out var r200))
                        responseElement = r200;
                    else if (responses.TryGetProperty("201", out var r201))
                        responseElement = r201;
                    else
                    {
                        foreach (var resp in responses.EnumerateObject())
                        {
                            if (resp.Name.StartsWith("2"))
                            {
                                responseElement = resp.Value;
                                break;
                            }
                        }
                    }

                    if (responseElement.HasValue && responseElement.Value.TryGetProperty("content", out var respContent))
                    {
                        if (respContent.TryGetProperty("application/json", out var jsonResp) &&
                            jsonResp.TryGetProperty("schema", out var respSchema))
                        {
                            endpoint.ResponseSchema = respSchema.GetRawText();
                        }
                    }
                }

                info.Endpoints.Add(endpoint);
            }
        }

        return info;
    }

    /// <summary>
    /// 判断是否为 HTTP 方法
    /// </summary>
    private static bool IsHttpMethod(string method)
    {
        return method is "GET" or "POST" or "PUT" or "DELETE" or "PATCH" or "HEAD" or "OPTIONS" or "TRACE";
    }

    /// <summary>
    /// 构建简化的端点列表
    /// </summary>
    private string BuildSimplifiedEndpointList(List<EndpointInfo> endpoints)
    {
        var sb = new StringBuilder();
        var index = 0;
        foreach (var ep in endpoints.Take(30)) // 限制数量以节省 Token
        {
            index++;
            sb.AppendLine($"{index}. {ep.Method} {ep.Path} - {ep.Summary}");
        }
        return sb.ToString();
    }

    /// <summary>
    /// 构建 MCP 服务列表
    /// </summary>
    private string BuildMcpServicesList()
    {
        if (_mcpClientResolver == null)
            return "";

        var services = _mcpClientResolver.GetRegisteredServiceNames();
        if (services.Count == 0)
            return "";

        var sb = new StringBuilder();
        sb.AppendLine("\n可用的 MCP 服务（如需加密/签名等操作可使用）：");
        foreach (var service in services)
        {
            sb.AppendLine($"  - {service}");
        }
        return sb.ToString();
    }

    /// <summary>
    /// 解析大纲 JSON
    /// </summary>
    private TestPlanOutline ParseOutline(string outlineJson, ApiDocInfo apiInfo)
    {
        var outline = new TestPlanOutline();

        try
        {
            var doc = JsonDocument.Parse(outlineJson);

            if (doc.RootElement.TryGetProperty("variableFlow", out var vf))
                outline.VariableFlow = vf.GetString() ?? "";

            if (doc.RootElement.TryGetProperty("outline", out var outlineArray))
            {
                foreach (var step in outlineArray.EnumerateArray())
                {
                    var outlineStep = new OutlineStep
                    {
                        StepNumber = step.TryGetProperty("stepNumber", out var sn) ? sn.GetInt32() : 0,
                        StepType = step.TryGetProperty("stepType", out var st) ? st.GetString() ?? "http" : "http",
                        Description = step.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "",
                        Method = step.TryGetProperty("method", out var m) ? m.GetString()?.ToUpperInvariant() ?? "" : "",
                        Path = step.TryGetProperty("path", out var p) ? p.GetString() ?? "" : "",
                        McpServiceName = step.TryGetProperty("mcpServiceName", out var msn) ? msn.GetString() : null,
                        McpToolName = step.TryGetProperty("mcpToolName", out var mtn) ? mtn.GetString() : null
                    };

                    if (step.TryGetProperty("extractVariables", out var ev) && ev.ValueKind == JsonValueKind.Array)
                    {
                        outlineStep.ExtractVariables = ev.EnumerateArray()
                            .Where(e => e.ValueKind == JsonValueKind.String)
                            .Select(e => e.GetString() ?? "")
                            .Where(s => !string.IsNullOrEmpty(s))
                            .ToList();
                    }

                    if (step.TryGetProperty("usesVariables", out var uv) && uv.ValueKind == JsonValueKind.Array)
                    {
                        outlineStep.UsesVariables = uv.EnumerateArray()
                            .Where(e => e.ValueKind == JsonValueKind.String)
                            .Select(e => e.GetString() ?? "")
                            .Where(s => !string.IsNullOrEmpty(s))
                            .ToList();
                    }

                    outline.Steps.Add(outlineStep);
                }
            }
        }
        catch { }

        return outline;
    }

    /// <summary>
    /// 格式化大纲供用户确认（只返回可读格式，不含 JSON）
    /// </summary>
    private string FormatOutlineForUser(TestPlanOutline outline, string requirement)
    {
        var sb = new StringBuilder();
        sb.AppendLine("?? 测试计划大纲");
        sb.AppendLine();
        
        // 截取需求描述，避免太长
        var reqDisplay = requirement.Length > 50 ? requirement.Substring(0, 50) + "..." : requirement;
        sb.AppendLine($"根据您的需求「{reqDisplay}」，我规划了以下测试步骤：");
        sb.AppendLine();
        sb.AppendLine("┌────┬──────────────────────────┬─────────────────────────┬──────────────────┐");
        sb.AppendLine("│ #  │ 步骤描述                  │ 类型/接口                │ 说明              │");
        sb.AppendLine("├────┼──────────────────────────┼─────────────────────────┼──────────────────┤");

        foreach (var step in outline.Steps)
        {
            var typeInfo = step.StepType == "mcp"
                ? $"?? MCP: {step.McpServiceName}"
                : $"?? {step.Method} {step.Path}";

            var note = "";
            if (step.ExtractVariables?.Count > 0)
                note = $"提取: {string.Join(",", step.ExtractVariables)}";
            if (step.UsesVariables?.Count > 0)
            {
                var usesNote = $"使用: {string.Join(",", step.UsesVariables)}";
                note = string.IsNullOrEmpty(note) ? usesNote : $"{note}; {usesNote}";
            }

            sb.AppendLine($"│ {step.StepNumber,-2} │ {Truncate(step.Description, 24),-24} │ {Truncate(typeInfo, 23),-23} │ {Truncate(note, 16),-16} │");
        }

        sb.AppendLine("└────┴──────────────────────────┴─────────────────────────┴──────────────────┘");

        if (!string.IsNullOrEmpty(outline.VariableFlow))
        {
            sb.AppendLine();
            sb.AppendLine($"?? 变量传递：{outline.VariableFlow}");
        }

        sb.AppendLine();
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
        sb.AppendLine("? 请选择操作：");
        sb.AppendLine("   ? 输入「确认」→ 生成完整测试计划");
        sb.AppendLine("   ? 输入修改意见 → 如「还需要测试删除功能」「第2步改成查询单个用户」");
        sb.AppendLine("   ? 输入「取消」→ 放弃本次生成");
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");

        return sb.ToString();
    }

    private static string Truncate(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text)) return "";
        return text.Length <= maxLength ? text : text.Substring(0, maxLength - 2) + "..";
    }

    /// <summary>
    /// 从 LLM 结果中提取 JSON
    /// </summary>
    private static string ExtractJsonFromResult(string text)
    {
        text = text.Trim();

        if (text.StartsWith("{") || text.StartsWith("["))
            return RemoveJsonComments(text);

        var jsonStart = text.IndexOf("{");
        var jsonEnd = text.LastIndexOf("}");
        if (jsonStart >= 0 && jsonEnd > jsonStart)
            return RemoveJsonComments(text.Substring(jsonStart, jsonEnd - jsonStart + 1));

        jsonStart = text.IndexOf("[");
        jsonEnd = text.LastIndexOf("]");
        if (jsonStart >= 0 && jsonEnd > jsonStart)
            return RemoveJsonComments(text.Substring(jsonStart, jsonEnd - jsonStart + 1));

        return text;
    }

    /// <summary>
    /// 移除 JSON 中的注释
    /// </summary>
    private static string RemoveJsonComments(string json)
    {
        var result = new StringBuilder();
        var inString = false;
        var escapeNext = false;
        var i = 0;

        while (i < json.Length)
        {
            var c = json[i];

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

            if (c == '"')
            {
                result.Append(c);
                inString = !inString;
                i++;
                continue;
            }

            if (inString)
            {
                result.Append(c);
                i++;
                continue;
            }

            // 处理 // 注释
            if (c == '/' && i + 1 < json.Length && json[i + 1] == '/')
            {
                i += 2;
                while (i < json.Length && json[i] != '\n' && json[i] != '\r')
                    i++;
                continue;
            }

            // 处理 /* */ 注释
            if (c == '/' && i + 1 < json.Length && json[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < json.Length && !(json[i] == '*' && json[i + 1] == '/'))
                    i++;
                if (i + 1 < json.Length)
                    i += 2;
                continue;
            }

            result.Append(c);
            i++;
        }

        return result.ToString().Trim();
    }

    #endregion

    #region 内部数据结构

    private class ApiDocInfo
    {
        public string BaseUrl { get; set; } = "";
        public string ApiPathPrefix { get; set; } = "";
        public List<EndpointInfo> Endpoints { get; set; } = new();
    }

    private class EndpointInfo
    {
        public string Method { get; set; } = "";
        public string Path { get; set; } = "";
        public string Summary { get; set; } = "";
        public List<ParamInfo> Parameters { get; set; } = new();
        public string? RequestBodySchema { get; set; }
        public string? RequestBodyExample { get; set; }
        public string? ResponseSchema { get; set; }
    }

    private class ParamInfo
    {
        public string Name { get; set; } = "";
        public string In { get; set; } = "query";
        public string Type { get; set; } = "string";
        public bool Required { get; set; }
    }

    private class TestPlanOutline
    {
        public string Requirement { get; set; } = "";
        public string VariableFlow { get; set; } = "";
        public List<OutlineStep> Steps { get; set; } = new();
    }

    private class OutlineStep
    {
        public int StepNumber { get; set; }
        public string StepType { get; set; } = "http";
        public string Description { get; set; } = "";
        public string Method { get; set; } = "";
        public string Path { get; set; } = "";
        public string? McpServiceName { get; set; }
        public string? McpToolName { get; set; }
        public List<string> ExtractVariables { get; set; } = new();
        public List<string> UsesVariables { get; set; } = new();
    }

    private class StepSchema
    {
        public int StepNumber { get; set; }
        public string StepType { get; set; } = "http";
        public string Description { get; set; } = "";
        
        // HTTP 字段
        public string Method { get; set; } = "";
        public string Path { get; set; } = "";
        public List<ParamInfo>? Parameters { get; set; }
        public string? RequestBodySchema { get; set; }
        public string? RequestBodyExample { get; set; }
        public string? ResponseSchema { get; set; }
        
        // MCP 字段
        public string? McpServiceName { get; set; }
        public string? McpToolName { get; set; }
        public string? McpToolInputSchema { get; set; }
        
        // 变量
        public List<string>? ExtractVariables { get; set; }
        public List<string>? UsesVariables { get; set; }
        
        // 验证
        public bool IsValid { get; set; }
        public string? ValidationError { get; set; }
    }

    private struct TestDataItem
    {
        public JsonElement TestData { get; set; }
        public JsonElement Headers { get; set; }
        public JsonElement ExtractVars { get; set; }
    }

    #endregion
}
