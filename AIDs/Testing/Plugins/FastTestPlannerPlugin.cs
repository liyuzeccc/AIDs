using System.Text.Json;
using AIDs.Testing.Models;
using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace AIDs.Testing.Plugins;

/// <summary>
/// 快速测试计划生成插件 - 跳过澄清步骤，直接生成测试计划
/// </summary>
public sealed class FastTestPlannerPlugin
{
    private readonly Kernel _kernel;

    public FastTestPlannerPlugin(Kernel kernel)
    {
        _kernel = kernel;
    }

    [KernelFunction, Description("快速生成测试计划（跳过澄清步骤）")]
    public async Task<string> GenerateTestPlanFast(
        [Description("用户需求描述")] string requirement,
        [Description("API 文档 JSON")] string apiDocJson)
    {
        var simplifiedApiDoc = ExtractSimplifiedApiDoc(apiDocJson);
        
        var prompt = $@"
根据需求和API文档，直接生成测试计划（不要提问）。

需求：{requirement}
API：{simplifiedApiDoc}

返回JSON（无需解释）：
{{
  ""name"": ""测试计划名称"",
  ""description"": ""简短描述"",
  ""steps"": [
    {{
      ""stepNumber"": 1,
      ""description"": ""步骤描述"",
      ""method"": ""POST"",
      ""url"": ""完整URL"",
      ""headers"": {{""Authorization"": ""Bearer {{{{token}}}}""}},
      ""requestBody"": ""{{{{key:value}}}}"",
      ""assertion"": {{""expectedStatusCode"": 200}},
      ""variableExtractions"": [{{""variableName"": ""token"", ""jsonPath"": ""$.token""}}]
    }}
  ]
}}

假设：
- 如果需要认证，默认使用Bearer Token
- 测试账号: testuser/test123
- 第一步是登录（如果需要）
";

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var result = await _kernel.InvokePromptAsync(prompt, cancellationToken: cts.Token);
            return ExtractJson(result.ToString());
        }
        catch
        {
            return GenerateFallbackPlan(requirement, simplifiedApiDoc);
        }
    }

    private string ExtractSimplifiedApiDoc(string apiDocJson)
    {
        try
        {
            var doc = JsonDocument.Parse(apiDocJson);
            var result = "";
            
            if (doc.RootElement.TryGetProperty("baseUrl", out var baseUrl))
            {
                result = $"URL: {baseUrl.GetString()}\n";
            }
            
            if (doc.RootElement.TryGetProperty("endpoints", out var endpoints))
            {
                result += "端点:\n";
                foreach (var ep in endpoints.EnumerateArray())
                {
                    if (ep.TryGetProperty("method", out var method) && 
                        ep.TryGetProperty("path", out var path))
                    {
                        result += $"{method.GetString()} {path.GetString()}\n";
                    }

                    if (ep.TryGetProperty("parameters", out var parameters) && parameters.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var param in parameters.EnumerateArray())
                        {
                            if (param.ValueKind != JsonValueKind.Object) continue;
                            var name = param.TryGetProperty("name", out var pn) ? pn.GetString() : "";
                            var location = param.TryGetProperty("in", out var pi) ? pi.GetString() : "query";
                            var type = param.TryGetProperty("type", out var pt) ? pt.GetString() : "string";
                            if (!string.IsNullOrWhiteSpace(name))
                            {
                                result += $"  参数: {name} ({location}, {type})\n";
                            }
                        }
                    }

                    if (ep.TryGetProperty("requestBodySchema", out var reqBodySchema) &&
                        reqBodySchema.TryGetProperty("_example", out var example))
                    {
                        var exampleJson = JsonSerializer.Serialize(example, new JsonSerializerOptions { WriteIndented = true });
                        result += $"  请求体示例:\n{exampleJson}\n";
                    }
                }
            }
            
            return result;
        }
        catch
        {
            return "API文档已提供";
        }
    }

    private string ExtractJson(string text)
    {
        var jsonStart = text.IndexOf("{");
        var jsonEnd = text.LastIndexOf("}");
        if (jsonStart >= 0 && jsonEnd > jsonStart)
        {
            return text.Substring(jsonStart, jsonEnd - jsonStart + 1);
        }
        return text;
    }

    private string GenerateFallbackPlan(string requirement, string apiDoc)
    {
        return $$"""
{
  "name": "自动生成的测试计划",
  "description": "{{requirement}}",
  "steps": [
    {
      "stepNumber": 1,
      "description": "执行API测试",
      "method": "GET",
      "url": "请手动配置URL",
      "assertion": {"expectedStatusCode": 200}
    }
  ]
}
""";
    }
}
