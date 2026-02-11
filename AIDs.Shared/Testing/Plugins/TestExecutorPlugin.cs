using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using AIDs.Shared.Shared.Mcp;
using AIDs.Shared.Shared.Models;
using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace AIDs.Shared.Testing.Plugins;

/// <summary>
/// 测试执行器 - 负责执行测试规划与测试步骤
/// </summary>
public sealed class TestExecutorPlugin
{
    private readonly HttpClient _httpClient = new();
    private readonly Dictionary<string, string> _variableContext = new();
    private readonly bool _debug = Environment.GetEnvironmentVariable("DEBUG_MODE") == "true";
    private readonly IMcpClientResolver? _mcpClientResolver;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public TestExecutorPlugin()
    {
    }

    public TestExecutorPlugin(object? pluginManager, object? kernel, object? configuration)
    {
        // 保持兼容性，接受但忽略这些参数
        _mcpClientResolver = pluginManager as IMcpClientResolver;
    }

    [KernelFunction, Description("执行完整测试计划（必须先确认）")]
    public async Task<string> ExecuteTestPlan(
        [Description("测试计划 JSON")] string testPlanJson)
    {
        if (string.IsNullOrWhiteSpace(testPlanJson))
        {
            return "? 无效的测试计划：内容为空";
        }

        if (_debug) Console.WriteLine($"\n[调试] ExecuteTestPlan 被调用，长度={testPlanJson.Length}");
        
        var plan = JsonSerializer.Deserialize<TestPlan>(testPlanJson);

        if (plan == null)
        {
            return "? 无效的测试计划：反序列化失败";
        }

        if (plan.Steps == null || plan.Steps.Count == 0)
        {
            return "? 测试计划不包含任何步骤 (steps)";
        }

        if (_debug) Console.WriteLine($"[调试] 测试计划状态: {plan.Status}");
        
        // ?? 强制状态检查
        if (plan.Status != TestPlanStatus.Confirmed)
        {
            var errorMsg = $@"
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
??  测试计划未经用户确认
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

当前状态: {plan.Status}
要求状态: Confirmed

请先让用户确认测试计划！
用户需要明确输入 '1' 或 '确认' 后，
将测试计划 JSON 中的 status 字段改为 ""Confirmed""，
然后再调用此函数。

━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
";
            Console.WriteLine(errorMsg);
            return errorMsg;
        }

        if (_debug) Console.WriteLine($"[调试] ? 状态检查通过，开始执行测试");
        
        plan.Status = TestPlanStatus.Running;
        _variableContext.Clear();

        var report = new TestReport
        {
            TestPlanId = plan.Id,
            Name = plan.Name,
            StartTime = DateTimeOffset.UtcNow,
            TotalSteps = plan.Steps.Count
        };

        var baseUrl = (plan.BaseUrl ?? string.Empty).TrimEnd('/');
        var apiPrefix = string.IsNullOrWhiteSpace(plan.ApiPathPrefix) ? string.Empty : "/" + plan.ApiPathPrefix.Trim('/');
        var originalApiPrefix = string.IsNullOrWhiteSpace(plan.OriginalApiPathPrefix) ? string.Empty : "/" + plan.OriginalApiPathPrefix.Trim('/');

        Console.WriteLine($"\n??  开始执行测试: {plan.Name}\n");

        foreach (var step in plan.Steps)
        {
            var result = await ExecuteSingleStepAsync(step, baseUrl, apiPrefix, originalApiPrefix);
            report.StepResults.Add(result);

            PrintStepResult(result);

            switch (result.Status)
            {
                case TestStepStatus.Passed:
                    report.PassedSteps++;
                    break;
                case TestStepStatus.Failed:
                    report.FailedSteps++;
                    break;
                case TestStepStatus.Skipped:
                    report.SkippedSteps++;
                    break;
            }

            if (result.Status == TestStepStatus.Failed)
            {
                Console.WriteLine($"??  步骤 {step.StepNumber} 失败，终止后续执行\n");
                break;
            }
        }

        report.EndTime = DateTimeOffset.UtcNow;
        plan.Status = TestPlanStatus.Completed;

        Console.WriteLine(report.GetSummary());

        return JsonSerializer.Serialize(report, JsonOptions);
    }

    [KernelFunction, Description("执行单个测试步骤")]
    public async Task<string> ExecuteSingleStep(
        [Description("测试步骤 JSON")] string stepJson)
    {
        var step = JsonSerializer.Deserialize<TestStep>(stepJson);
        if (step == null)
        {
            return "? 无效的测试步骤";
        }

        var result = await ExecuteSingleStepAsync(step);
        return JsonSerializer.Serialize(result, JsonOptions);
    }

    private async Task<TestStepResult> ExecuteSingleStepAsync(TestStep step, string baseUrl, string apiPrefix, string originalApiPrefix)
    {
        var sw = Stopwatch.StartNew();
        var result = new TestStepResult
        {
            StepNumber = step.StepNumber,
            Description = step.Description,
            StepType = step.StepType,
            ExecutedAt = DateTimeOffset.UtcNow,
            Status = TestStepStatus.Running
        };

        if (step.Skip)
        {
            result.Status = TestStepStatus.Skipped;
            result.ErrorMessage = "步骤已标记为跳过";
            result.ExecutionTime = sw.Elapsed;
            return result;
        }

        if (step.IsMcpStep)
        {
            return await ExecuteMcpStepAsync(step, result, sw);
        }

        try
        {
            if (string.IsNullOrWhiteSpace(step.Method) || string.IsNullOrWhiteSpace(step.Url))
            {
                result.Status = TestStepStatus.Failed;
                result.ErrorMessage = "步骤缺少 Method 或 Url";
                result.ExecutionTime = sw.Elapsed;
                return result;
            }

            // 解析 headers/body/断言（兼容 request/expected）
            var effectiveHeaders = step.Headers ?? step.Request?.Headers;
            string? effectiveBody = null;

            if (step.RequestBody.HasValue)
            {
                var rb = step.RequestBody.Value;
                effectiveBody = rb.ValueKind switch
                {
                    JsonValueKind.String => rb.GetString(),
                    JsonValueKind.Object or JsonValueKind.Array or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => rb.GetRawText(),
                    _ => null
                };
            }
            else if (step.Request?.Body is not null)
            {
                effectiveBody = JsonSerializer.Serialize(step.Request.Body);
            }

            var effectiveAssertion = step.Assertion;
            List<string>? expectedContainsList = null;
            if (effectiveAssertion == null && step.Expected != null)
            {
                effectiveAssertion = new TestStepAssertion
                {
                    ExpectedStatusCode = step.Expected.StatusCode,
                    ExpectedResponseContains = null
                };
                expectedContainsList = step.Expected.ResponseContains;
            }
            else if (step.Expected?.ResponseContains is { Count: > 0 })
            {
                expectedContainsList = step.Expected.ResponseContains;
            }

            var url = BuildFullUrl(baseUrl, apiPrefix, originalApiPrefix, ReplaceVariablesSafe(step.Url));
            var body = !string.IsNullOrEmpty(effectiveBody) ? ReplaceVariablesSafe(effectiveBody) : null;

            var request = new HttpRequestMessage(new HttpMethod(step.Method), url);

            if (effectiveHeaders != null)
            {
                foreach (var header in effectiveHeaders)
                {
                    var value = ReplaceVariablesSafe(header.Value);
                    request.Headers.TryAddWithoutValidation(header.Key, value);
                }
            }

            if (!string.IsNullOrEmpty(body))
            {
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            }

            var response = await _httpClient.SendAsync(request);

            result.StatusCode = (int)response.StatusCode;
            var rawBody = await response.Content.ReadAsStringAsync();
            result.ResponseBody = DecodeUnicodeEscapes(rawBody);
            result.ResponseHeaders = response.Headers.ToDictionary(h => h.Key, h => string.Join(", ", h.Value));
            result.ExecutionTime = sw.Elapsed;

            if (effectiveAssertion != null)
            {
                if (effectiveAssertion.ExpectedStatusCode.HasValue)
                {
                    if (result.StatusCode == effectiveAssertion.ExpectedStatusCode.Value)
                    {
                        result.Status = TestStepStatus.Passed;
                    }
                    else
                    {
                        result.Status = TestStepStatus.Failed;
                        result.ErrorMessage = $"状态码不匹配: 期望 {effectiveAssertion.ExpectedStatusCode}, 实际 {result.StatusCode}";
                    }
                }
                else
                {
                    result.Status = response.IsSuccessStatusCode ? TestStepStatus.Passed : TestStepStatus.Failed;
                }

                // 支持 Expected.ResponseContains 列表；若不存在则退回单一 ExpectedResponseContains
                if (result.Status == TestStepStatus.Passed)
                {
                    if (expectedContainsList is { Count: > 0 })
                    {
                        if (string.IsNullOrEmpty(result.ResponseBody) || expectedContainsList.Any(item => !result.ResponseBody.Contains(item, StringComparison.OrdinalIgnoreCase)))
                        {
                            result.Status = TestStepStatus.Failed;
                            result.ErrorMessage = $"响应未包含全部预期字段: {string.Join(", ", expectedContainsList)}";
                        }
                    }
                    else if (!string.IsNullOrEmpty(effectiveAssertion.ExpectedResponseContains))
                    {
                        if (string.IsNullOrEmpty(result.ResponseBody) || !result.ResponseBody.Contains(effectiveAssertion.ExpectedResponseContains, StringComparison.OrdinalIgnoreCase))
                        {
                            result.Status = TestStepStatus.Failed;
                            result.ErrorMessage = $"响应不包含预期内容: {effectiveAssertion.ExpectedResponseContains}";
                        }
                    }
                }
                
                // 支持 ExpectedFields 字段验证（如 isSucceeded: true）
                if (result.Status == TestStepStatus.Passed && effectiveAssertion.ExpectedFields is { Count: > 0 })
                {
                    if (!string.IsNullOrEmpty(result.ResponseBody))
                    {
                        try
                        {
                            using var doc = JsonDocument.Parse(result.ResponseBody);
                            var root = doc.RootElement;
                            
                            foreach (var expectedField in effectiveAssertion.ExpectedFields)
                            {
                                var actualValue = ExtractJsonPath(root, expectedField.Key);
                                var expectedValue = expectedField.Value?.ToString();
                                
                                if (actualValue == null)
                                {
                                    result.Status = TestStepStatus.Failed;
                                    result.ErrorMessage = $"业务字段验证失败: 字段 '{expectedField.Key}' 不存在";
                                    break;
                                }
                                
                                // 比较值（支持布尔、数字、字符串）
                                var actualNormalized = actualValue.Trim().ToLower();
                                var expectedNormalized = expectedValue?.Trim().ToLower() ?? "";
                                
                                if (actualNormalized != expectedNormalized)
                                {
                                    result.Status = TestStepStatus.Failed;
                                    result.ErrorMessage = $"业务字段验证失败: '{expectedField.Key}' 期望 {expectedValue}, 实际 {actualValue}";
                                    break;
                                }
                                
                                if (_debug)
                                {
                                    Console.WriteLine($"[调试] ? 字段验证通过: {expectedField.Key} = {actualValue}");
                                }
                            }
                        }
                        catch (JsonException ex)
                        {
                            if (_debug) Console.WriteLine($"[调试] ?? ExpectedFields 验证时 JSON 解析失败: {ex.Message}");
                        }
                    }
                }
            }
            else
            {
                result.Status = response.IsSuccessStatusCode ? TestStepStatus.Passed : TestStepStatus.Failed;
            }

            await ExtractVariablesAsync(step, result);
        }
        catch (Exception ex)
        {
            result.Status = TestStepStatus.Failed;
            result.ErrorMessage = ex.Message;
            result.ExecutionTime = sw.Elapsed;
        }

        return result;
    }

    private async Task<TestStepResult> ExecuteMcpStepAsync(TestStep step, TestStepResult result, Stopwatch sw)
    {
        try
        {
            if (_mcpClientResolver == null)
            {
                result.Status = TestStepStatus.Failed;
                result.ErrorMessage = "未配置 MCP 客户端解析器";
                result.ExecutionTime = sw.Elapsed;
                return result;
            }

            if (string.IsNullOrWhiteSpace(step.McpServiceName) || string.IsNullOrWhiteSpace(step.McpToolName))
            {
                result.Status = TestStepStatus.Failed;
                result.ErrorMessage = "MCP 步骤缺少 mcpServiceName 或 mcpToolName";
                result.ExecutionTime = sw.Elapsed;
                return result;
            }

            var mcpClient = _mcpClientResolver.GetMcpClient(step.McpServiceName);
            if (mcpClient == null)
            {
                result.Status = TestStepStatus.Failed;
                result.ErrorMessage = $"MCP 服务不存在: {step.McpServiceName}";
                result.ExecutionTime = sw.Elapsed;
                return result;
            }

            var arguments = BuildMcpArguments(step.McpToolArguments);
            var toolResult = await mcpClient.CallToolAsync(step.McpToolName, arguments);

            var resultJson = JsonSerializer.Serialize(toolResult, JsonOptions);
            result.McpServiceName = step.McpServiceName;
            result.McpToolName = step.McpToolName;
            result.McpResult = resultJson;
            result.ResponseBody = ExtractMcpResponseBody(toolResult, resultJson);
            result.ExecutionTime = sw.Elapsed;
            result.Status = TestStepStatus.Passed;

            await ExtractVariablesAsync(step, result);
        }
        catch (Exception ex)
        {
            result.Status = TestStepStatus.Failed;
            result.ErrorMessage = ex.Message;
            result.ExecutionTime = sw.Elapsed;
        }

        return result;
    }

    private string ExtractMcpResponseBody(JsonElement toolResult, string fallbackJson)
    {
        try
        {
            if (toolResult.ValueKind == JsonValueKind.Object
                && toolResult.TryGetProperty("content", out var content)
                && content.ValueKind == JsonValueKind.Array
                && content.GetArrayLength() > 0)
            {
                var first = content[0];
                if (first.ValueKind == JsonValueKind.Object
                    && first.TryGetProperty("text", out var textEl)
                    && textEl.ValueKind == JsonValueKind.String)
                {
                    var text = textEl.GetString();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        return text;
                    }
                }
            }
        }
        catch
        {
            // ignore and fallback
        }

        return fallbackJson;
    }

    private JsonElement BuildMcpArguments(JsonElement? arguments)
    {
        if (!arguments.HasValue || arguments.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return JsonDocument.Parse("{}").RootElement;
        }

        var raw = arguments.Value.ValueKind == JsonValueKind.String
            ? arguments.Value.GetString() ?? "{}"
            : arguments.Value.GetRawText();

        raw = ReplaceVariablesSafe(raw);
        return JsonDocument.Parse(raw).RootElement;
    }

    private async Task ExtractVariablesAsync(TestStep step, TestStepResult result)
    {
        if (step.VariableExtractions == null || string.IsNullOrEmpty(result.ResponseBody))
        {
            return;
        }

        result.ExtractedVariables = new Dictionary<string, string>();
        try
        {
            if (_debug)
            {
                Console.WriteLine($"\n[调试] ════════════════════════════════════════");
                Console.WriteLine($"[调试] 开始提取变量");
                Console.WriteLine($"[调试] 响应体长度: {result.ResponseBody.Length} 字符");
            }

            var responseJson = JsonDocument.Parse(result.ResponseBody);

            foreach (var extraction in step.VariableExtractions)
            {
                if (_debug)
                {
                    Console.WriteLine($"\n[调试] 变量提取配置:");
                    Console.WriteLine($"[调试]   variableName: {extraction.VariableName}");
                    Console.WriteLine($"[调试]   jsonPath: {extraction.JsonPath}");
                }

                var value = ExtractJsonPath(responseJson.RootElement, extraction.JsonPath);
                if (value != null)
                {
                    _variableContext[extraction.VariableName] = value;
                    result.ExtractedVariables[extraction.VariableName] = value;
                    if (_debug)
                    {
                        var displayValue = SafeSubstring(value, 100);
                        Console.WriteLine($"[调试] ? 直接提取成功");
                        Console.WriteLine($"[调试]   值: {displayValue}");
                        Console.WriteLine($"[调试]   已保存到上下文");
                    }
                }
                else
                {
                    if (_debug)
                    {
                        Console.WriteLine($"[调试] ? 直接提取失败 (JsonPath 不匹配)");
                        Console.WriteLine($"[调试]   尝试 AI 启发式恢复...");
                    }
                    // 提取失败，尝试通过 AI 协助找到正确的路径
                    var recovery = await TryRecoverVariableExtractionWithModelAsync(
                        result.ResponseBody, 
                        responseJson.RootElement, 
                        extraction.VariableName,
                        extraction.JsonPath  // 传入原始 JsonPath 作为上下文
                    );
                    if (recovery.Recovered && recovery.Value != null)
                    {
                        _variableContext[extraction.VariableName] = recovery.Value;
                        result.ExtractedVariables[extraction.VariableName] = recovery.Value;
                        if (_debug)
                        {
                            var displayValue = SafeSubstring(recovery.Value, 100);
                            Console.WriteLine($"[调试] ? AI 恢复成功");
                            Console.WriteLine($"[调试]   值: {displayValue}");
                            Console.WriteLine($"[调试]   已保存到上下文");
                        }
                    }
                    else
                    {
                        if (_debug)
                        {
                            Console.WriteLine($"[调试] ? 无法提取变量");
                            Console.WriteLine($"[调试]   原因: JsonPath '{extraction.JsonPath}' 未找到且 AI 无法恢复");
                            Console.WriteLine($"[调试]   ?? 建议:");
                            Console.WriteLine($"[调试]      1. 检查 JsonPath 是否正确");
                            Console.WriteLine($"[调试]      2. 检查响应 JSON 结构是否与期望一致");
                            Console.WriteLine($"[调试]      3. 启用 DEBUG_MODE 查看响应内容");
                        }
                    }
                }
            }
            
            if (_debug)
            {
                Console.WriteLine($"\n[调试] 变量提取完成");
                Console.WriteLine($"[调试] 当前上下文变量数: {_variableContext.Count}");
                foreach (var kv in _variableContext)
                {
                    var displayValue = SafeSubstring(kv.Value, 50);
                    Console.WriteLine($"[调试]   ? {kv.Key} = {displayValue}");
                }
                Console.WriteLine($"[调试] ════════════════════════════════════════\n");
            }
        }
        catch (Exception ex)
        {
            if (_debug)
            {
                Console.WriteLine($"[调试] ? 变量提取异常: {ex.Message}");
                Console.WriteLine($"[调试] 堆栈跟踪: {ex.StackTrace}");
            }
        }
    }

    // 默认兼容旧调用
    private Task<TestStepResult> ExecuteSingleStepAsync(TestStep step)
        => ExecuteSingleStepAsync(step, string.Empty, string.Empty, string.Empty);

    private string ReplaceVariablesSafe(string? template)
    {
        if (string.IsNullOrEmpty(template)) return template ?? string.Empty;

        var result = template;
        var replacementCount = 0;

        if (_debug)
        {
            Console.WriteLine($"\n[调试] ════════════════════════════════════════");
            Console.WriteLine($"[调试] ReplaceVariablesSafe 被调用");
            Console.WriteLine($"[调试] 输入模板: {SafeSubstring(template, 200)}");
            
            if (_variableContext.Count == 0)
            {
                Console.WriteLine($"[调试] ??  当前变量上下文为空！无法进行任何替换");
            }
            else
            {
                Console.WriteLine($"[调试] 当前变量上下文 ({_variableContext.Count} 个):");
                foreach (var kv in _variableContext)
                {
                    var displayValue = SafeSubstring(kv.Value, 50);
                    Console.WriteLine($"[调试]   ? {kv.Key} = {displayValue}");
                }
            }
        }

        // 支持 <<variableName>> 格式（新格式，与 prompt 一致）
        result = Regex.Replace(result, @"<<(\w+)>>", match =>
        {
            var varName = match.Groups[1].Value;
            if (_variableContext.TryGetValue(varName, out var value))
            {
                replacementCount++;
                if (_debug) Console.WriteLine($"[调试] ? 替换变量: <<{varName}>>");
                return value;
            }
            if (_debug)
            {
                Console.WriteLine($"[调试] ? 未找到变量: <<{varName}>>");
                Console.WriteLine($"[调试]   可用变量: {string.Join(", ", _variableContext.Keys)}");
            }
            return match.Value;
        });

        // 支持 $variableName$ 格式（OptimizedPlanner 使用的格式）
        result = Regex.Replace(result, @"\$(\w+)\$", match =>
        {
            var varName = match.Groups[1].Value;
            if (_variableContext.TryGetValue(varName, out var value))
            {
                replacementCount++;
                if (_debug) Console.WriteLine($"[调试] ? 替换变量: ${varName}$");
                return value;
            }
            if (_debug)
            {
                Console.WriteLine($"[调试] ? 未找到变量: ${varName}$");
                Console.WriteLine($"[调试]   可用变量: {string.Join(", ", _variableContext.Keys)}");
            }
            return match.Value;
        });

        // 支持 {{variableName}} 格式（旧格式，保持兼容）
        result = Regex.Replace(result, @"\{\{(\w+)\}\}", match =>
        {
            var varName = match.Groups[1].Value;
            if (_variableContext.TryGetValue(varName, out var value))
            {
                replacementCount++;
                if (_debug) Console.WriteLine($"[调试] ? 替换变量: {{{{{varName}}}}}");
                return value;
            }
            if (_debug)
            {
                Console.WriteLine($"[调试] ? 未找到变量: {{{{{varName}}}}}");
                Console.WriteLine($"[调试]   可用变量: {string.Join(", ", _variableContext.Keys)}");
                Console.WriteLine($"[调试]   ?? 提示: 确保变量在使用前已被提取（区分大小写）");
            }
            return match.Value;
        });

        if (_debug)
        {
            if (replacementCount > 0)
            {
                Console.WriteLine($"[调试] ? 替换完成: 共替换 {replacementCount} 个变量");
                Console.WriteLine($"[调试] 输出结果: {SafeSubstring(result, 200)}");
            }
            else if (template.Contains("<<") || template.Contains("{{") || Regex.IsMatch(template, @"\$\w+\$"))
            {
                Console.WriteLine($"[调试] ??  模板中包含变量占位符但未进行任何替换");
            }
            Console.WriteLine($"[调试] ════════════════════════════════════════\n");
        }

        return result;
    }

    private static string SafeSubstring(string input, int maxLength)
    {
        if (string.IsNullOrEmpty(input) || input.Length <= maxLength)
        {
            return input;
        }

        var cutIndex = maxLength;
        while (cutIndex > 0 && char.IsLowSurrogate(input[cutIndex - 1]))
        {
            cutIndex--;
        }

        if (cutIndex == 0)
        {
            return input;
        }

        return input[..cutIndex] + "...";
    }

    private string? ExtractJsonPath(JsonElement element, string jsonPath)
    {
        var parts = jsonPath.TrimStart('$', '.').Split('.');
        var current = element;

        foreach (var part in parts)
        {
            // 检查当前元素是否为 null 或不是对象类型
            if (current.ValueKind == JsonValueKind.Null || current.ValueKind == JsonValueKind.Undefined)
            {
                return null; // 路径的父元素为 null 或 undefined
            }
            
            if (current.ValueKind != JsonValueKind.Object && current.ValueKind != JsonValueKind.Array)
            {
                return null; // 父元素不是对象或数组类型
            }
            
            if (current.TryGetProperty(part, out var next))
            {
                current = next;
            }
            else
            {
                return null; // 未找到属性
            }
        }

        // 处理最终值
        if (current.ValueKind == JsonValueKind.Null || current.ValueKind == JsonValueKind.Undefined)
        {
            return null; // 最终值为 null
        }

        return current.ValueKind == JsonValueKind.String ? current.GetString() : current.GetRawText();
    }

    /// <summary>
    /// 获取当前变量上下文（调试用）
    /// </summary>
    [KernelFunction, Description("获取当前变量上下文（调试用）")]
    public string GetVariableContext()
    {
        if (_variableContext.Count == 0)
        {
            return "变量上下文为空";
        }

        var result = new StringBuilder();
        result.AppendLine("当前变量上下文:");
        foreach (var kv in _variableContext)
        {
            var displayValue = kv.Value.Length > 100 ? kv.Value.Substring(0, 100) + "..." : kv.Value;
            result.AppendLine($"  {kv.Key} = {displayValue}");
        }
        return result.ToString();
    }

    #region 变量提取恢复辅助

    private sealed class ExtractionRecoveryResult
    {
        public bool Recovered { get; init; }
        public string? Value { get; init; }
    }

    private async Task<ExtractionRecoveryResult> TryRecoverVariableExtractionWithModelAsync(
        string responseText, 
        JsonElement responseRoot, 
        string variableName,
        string? originalJsonPath = null)
    {
        // 如果没有配置 AI，直接返回失败
        if (string.IsNullOrWhiteSpace(responseText) || string.IsNullOrWhiteSpace(variableName))
        {
            return new ExtractionRecoveryResult { Recovered = false };
        }

        // 简单启发式方法：尝试常见的字段名变体
        var candidates = new List<string>
        {
            variableName,
            variableName.ToLower(),
            variableName.ToUpper(),
            ToPascalCase(variableName),
            ToSnakeCase(variableName),
            ToCamelCase(variableName),
            // 常见通用字段名（加密/签名工具等）
            "result",
            "value",
            "data",
            "cipherText",
            "signature",
            "hash",
            "digest",
            "token"
        };

        try
        {
            foreach (var candidate in candidates.Distinct())
            {
                var value = ExtractJsonPath(responseRoot, candidate);
                if (value != null)
                {
                    if (_debug) Console.WriteLine($"[调试] AI 启发式恢复: 找到 {candidate}");
                    return new ExtractionRecoveryResult { Recovered = true, Value = value };
                }
            }
        }
        catch
        {
            // 忽略解析异常
        }

        return new ExtractionRecoveryResult { Recovered = false };
    }

    private static string ToPascalCase(string input) 
        => string.IsNullOrEmpty(input) ? input : char.ToUpper(input[0]) + input.Substring(1);

    private static string ToCamelCase(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        return char.ToLower(input[0]) + input.Substring(1);
    }

    private static string ToSnakeCase(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        return Regex.Replace(input, @"([a-z])([A-Z])", "$1_$2").ToLower();
    }

    #endregion

    private void PrintStepResult(TestStepResult result)
    {
        var statusIcon = result.Status switch
        {
            TestStepStatus.Passed => "?",
            TestStepStatus.Failed => "?",
            TestStepStatus.Skipped => "??",
            _ => "?"
        };

        Console.WriteLine($"┌─────────────────────────────────────────────────────");
        Console.WriteLine($"│ {statusIcon} 步骤 {result.StepNumber}: {result.Description}");
        Console.WriteLine($"├─────────────────────────────────────────────────────");
        Console.WriteLine($"│ 状态码: {result.StatusCode}");
        Console.WriteLine($"│ 耗时: {result.ExecutionTime.TotalMilliseconds:F0}ms");

        if (result.ExtractedVariables?.Count > 0)
        {
            Console.WriteLine($"│ 提取变量:");
            foreach (var kv in result.ExtractedVariables)
            {
                Console.WriteLine($"│   {kv.Key} = {kv.Value}");
            }
        }

        if (!string.IsNullOrEmpty(result.ErrorMessage))
        {
            Console.WriteLine($"│ ? 错误: {result.ErrorMessage}");
        }

        Console.WriteLine($"└─────────────────────────────────────────────────────\n");
    }

    private static string BuildFullUrl(string baseUrl, string apiPrefix, string originalApiPrefix, string stepUrl)
    {
        // 绝对地址直接返回
        if (Uri.TryCreate(stepUrl, UriKind.Absolute, out _))
        {
            return stepUrl;
        }

        var basePart = baseUrl?.TrimEnd('/') ?? string.Empty;
        var prefixPart = string.IsNullOrWhiteSpace(apiPrefix) ? string.Empty : "/" + apiPrefix.Trim('/');
        var originalPrefixPart = string.IsNullOrWhiteSpace(originalApiPrefix) ? string.Empty : "/" + originalApiPrefix.Trim('/');
        var pathPart = stepUrl.StartsWith('/') ? stepUrl : "/" + stepUrl;

        // 如果步骤路径以 originalApiPrefix 开头，则替换为 apiPrefix
        if (!string.IsNullOrWhiteSpace(originalPrefixPart) && !string.IsNullOrWhiteSpace(prefixPart))
        {
            if (pathPart.StartsWith(originalPrefixPart, StringComparison.OrdinalIgnoreCase))
            {
                pathPart = prefixPart + pathPart.Substring(originalPrefixPart.Length);
            }
        }

        if (string.IsNullOrWhiteSpace(basePart))
        {
            // 无 baseUrl，返回处理后的相对路径
            return pathPart;
        }

        return basePart + pathPart;
    }

    private static string DecodeUnicodeEscapes(string input)
    {
        if (string.IsNullOrEmpty(input)) return input ?? string.Empty;
        return Regex.Replace(input, @"\\u(?<Value>[0-9A-Fa-f]{4})", m =>
        {
            var hex = m.Groups["Value"].Value;
            var code = Convert.ToInt32(hex, 16);
            return char.ConvertFromUtf32(code);
        });
    }
}
