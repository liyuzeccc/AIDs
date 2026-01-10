using System.Text.Json;
using AIDs.Testing.Models;
using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace AIDs.Testing.Plugins;

public sealed class TestPlannerPlugin
{
    private readonly Kernel _kernel;

    public TestPlannerPlugin(Kernel kernel)
    {
        _kernel = kernel;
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

        // 优化5: 仅传递接口描述内容（包含基础信息与少量示例）
        var simplifiedApiDoc = "端点描述:\n";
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
                foreach (var ep in endpoints.EnumerateArray())
                {
                    var method = ep.TryGetProperty("method", out var m) ? m.GetString() : string.Empty;
                    var path = ep.TryGetProperty("path", out var p) ? p.GetString() : string.Empty;
                    var summary = ep.TryGetProperty("summary", out var s) ? $" - {s.GetString()}" : string.Empty;
                    var requestExample = ep.TryGetProperty("requestExample", out var req) ? req.GetRawText() : null;

                    simplifiedApiDoc += $"{method} {path}{summary}\n";
                    if (!string.IsNullOrWhiteSpace(requestExample))
                    {
                        simplifiedApiDoc += $"  示例请求: {requestExample}\n";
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

        // 优化2: 极简 prompt
        var prompt = $@"
需求：{requirement}
API：{simplifiedApiDoc}

返回JSON（最多3问题）：
{{""questions"":[""问题1""]}}

缺失信息：URL、认证、测试数据
完整返回：{{""questions"":[]}}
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
            
            // 提取 JSON
            if (!resultText.StartsWith("{"))
            {
                var jsonStart = resultText.IndexOf("{");
                var jsonEnd = resultText.LastIndexOf("}");
                if (jsonStart >= 0 && jsonEnd > jsonStart)
                {
                    resultText = resultText.Substring(jsonStart, jsonEnd - jsonStart + 1);
                }
                else
                {
                    return "{\"questions\":[]}";
                }
            }
            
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
        [Description("API 文档 JSON")] string apiDocJson,
        [Description("澄清的信息 JSON")] string? clarifiedInfoJson = null)
    {   
        var clarifiedSection = clarifiedInfoJson != null ? $"澄清的信息：\n{clarifiedInfoJson}" : "";
        
        // 优化5: 仅传递接口描述内容
        var simplifiedApiDoc = "端点描述:\n";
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
                foreach (var ep in endpoints.EnumerateArray().Take(5))
                {
                    var method = ep.TryGetProperty("method", out var m) ? m.GetString() : string.Empty;
                    var path = ep.TryGetProperty("path", out var p) ? p.GetString() : string.Empty;
                    var summary = ep.TryGetProperty("summary", out var s) ? $" - {s.GetString()}" : string.Empty;
                    var requestExample = ep.TryGetProperty("requestExample", out var req) ? req.GetRawText() : null;

                    simplifiedApiDoc += $"{method} {path}{summary}\n";
                    if (!string.IsNullOrWhiteSpace(requestExample))
                    {
                        simplifiedApiDoc += $"  示例请求: {requestExample}\n";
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
        
        var prompt = @$"
你是 API 测试计划生成专家。

用户需求：{requirement}

API 文档：
{simplifiedApiDoc}

{clarifiedSection}

生成正向流程测试计划（JSON格式）：
{{
  ""name"": ""测试计划名称"",
  ""description"": ""简短描述"",
  ""baseUrl"": ""baseUrl"",
  ""apiPathPrefix"": ""/apiPathPrefix"",
  ""originalApiPathPrefix"": ""/originalApiPathPrefix"",
  ""steps"": [
    {{
      ""stepNumber"": 1,
      ""description"": ""步骤描述"",
      ""method"": ""POST"",
      ""url"": ""完整URL"",
      ""headers"": {{""Authorization"": ""Bearer <<token>>""}},
      ""requestBody"": ""<<key:value>>"",
      ""assertion"": {{
        ""expectedStatusCode"": 200,
        ""expectedResponseContains"": ""token""
      }},
      ""variableExtractions"": [
        {{""variableName"": ""token"", ""jsonPath"": ""dollar.token""}}
      ]
    }}
  ]
}}

规则：
1. 字段名必须是 steps（数组），**禁止**使用 testCases/testcases/test_cases/test-cases；不要输出 testCases。
2. 变量引用：<<variableName>>（双尖括号，占位符示例）
3. jsonPath 用 dollar.字段名（实际使用时替换为$）
4. 第一步通常是登录/认证
5. status 默认 ""Draft""
6. 所有步骤的 url/method/headers/body 必须来源于 API 文档
7. 请求体字段、类型、嵌套结构必须与文档示例一致，禁止自造字段
8. Content-Type 按文档设置（如 application/json、form-data 等）
9. 对于必填字段未确认的，生成澄清问题，不要假设默认值
";

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            
            var result = await _kernel.InvokePromptAsync(
                prompt,
                new KernelArguments(),
                cancellationToken: cts.Token
            );
            
            return result.ToString();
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
                if (string.IsNullOrEmpty(step.Url))
                {
                    issues.Add($"步骤 {step.StepNumber}: 缺少 URL");
                }
                if (string.IsNullOrEmpty(step.Method))
                {
                    issues.Add($"步骤 {step.StepNumber}: 缺少 HTTP 方法");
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
}
