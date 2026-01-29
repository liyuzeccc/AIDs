using System.Text.Json;
using System.Text.Json.Serialization;
using AIDs.Testing.Models;

namespace AIDs.Utilities;

/// <summary>
/// 测试计划 JSON Schema 验证器和自动修复器
/// </summary>
public static class TestPlanSchemaValidator
{
    // 字段名映射（常见错误 → 正确名称）
    private static readonly Dictionary<string, string> FieldNameMapping = new(StringComparer.OrdinalIgnoreCase)
    {
        // TestStep 字段
        ["step"] = "stepNumber",
        ["stepNum"] = "stepNumber",
        ["stepno"] = "stepNumber",
        ["no"] = "stepNumber",
        
        ["type"] = "stepType",
        ["testType"] = "stepType",
        
        ["desc"] = "description",
        
        ["httpMethod"] = "method",
        ["http_method"] = "method",
        
        ["endpoint"] = "url",
        ["path"] = "url",
        ["uri"] = "url",
        
        ["body"] = "requestBody",
        ["request"] = "requestBody",
        ["req_body"] = "requestBody",
        
        ["headers"] = "headers",
        ["header"] = "headers",
        
        ["assertion"] = "assertion",
        ["expect"] = "assertion",
        ["expected"] = "assertion",
        
        ["variableExtractions"] = "variableExtractions",
        ["variables"] = "variableExtractions",
        ["extractions"] = "variableExtractions",
        
        // TestPlan 字段
        ["test_name"] = "name",
        ["testName"] = "name",
        
        ["test_description"] = "description",
        ["testDescription"] = "description",
        
        ["base_url"] = "baseUrl",
        ["baseurl"] = "baseUrl",
        
        ["api_path_prefix"] = "apiPathPrefix",
        ["apipathprefix"] = "apiPathPrefix",
        
        ["original_api_path_prefix"] = "originalApiPathPrefix",
        
        ["test_steps"] = "steps",
        ["teststeps"] = "steps",
        ["cases"] = "steps",
        ["testcases"] = "steps",
        ["test_cases"] = "steps",
        
        // VariableExtraction 字段
        ["variable_name"] = "variableName",
        ["varname"] = "variableName",
        
        ["json_path"] = "jsonPath",
        ["jsonpath"] = "jsonPath",
        ["path"] = "jsonPath",
        
        // TestStepAssertion 字段
        ["expected_status_code"] = "expectedStatusCode",
        ["expectedStatus"] = "expectedStatusCode",
        ["status_code"] = "expectedStatusCode",
        
        ["expected_response_contains"] = "expectedResponseContains",
        ["expectedResponse"] = "expectedResponseContains",
        ["response_contains"] = "expectedResponseContains",
        
        ["expected_fields"] = "expectedFields",
        ["expectedData"] = "expectedFields",
    };

    /// <summary>
    /// 获取测试模型的 JSON Schema 文档
    /// </summary>
    public static string GetTestPlanJsonSchema()
    {
        return @"{
  ""$schema"": ""http://json-schema.org/draft-07/schema#"",
  ""title"": ""TestPlan"",
  ""type"": ""object"",
  ""required"": [""steps""],
  ""properties"": {
    ""id"": { ""type"": ""string"" },
    ""name"": { ""type"": ""string"" },
    ""description"": { ""type"": ""string"" },
    ""baseUrl"": { ""type"": ""string"" },
    ""apiPathPrefix"": { ""type"": ""string"" },
    ""originalApiPathPrefix"": { ""type"": ""string"" },
    ""steps"": {
      ""type"": ""array"",
      ""items"": {
        ""type"": ""object"",
        ""required"": [""stepNumber"", ""method"", ""url""],
        ""properties"": {
          ""stepNumber"": { ""type"": ""integer"" },
          ""stepType"": { ""type"": ""string"", ""enum"": [""http"", ""mcp""] },
          ""description"": { ""type"": ""string"" },
          ""method"": { ""type"": ""string"", ""enum"": [""GET"", ""POST"", ""PUT"", ""DELETE"", ""PATCH"", ""OPTIONS"", ""HEAD""] },
          ""url"": { ""type"": ""string"" },
          ""headers"": { 
            ""type"": ""object"",
            ""additionalProperties"": { ""type"": ""string"" }
          },
          ""requestBody"": { },
          ""mcpServiceName"": { ""type"": ""string"" },
          ""mcpToolName"": { ""type"": ""string"" },
          ""mcpToolArguments"": { },
          ""assertion"": {
            ""type"": ""object"",
            ""properties"": {
              ""expectedStatusCode"": { ""type"": ""integer"" },
              ""expectedResponseContains"": { ""type"": ""string"" },
              ""expectedFields"": { ""type"": ""object"" }
            }
          },
          ""variableExtractions"": {
            ""type"": ""array"",
            ""items"": {
              ""type"": ""object"",
              ""required"": [""variableName"", ""jsonPath""],
              ""properties"": {
                ""variableName"": { ""type"": ""string"" },
                ""jsonPath"": { ""type"": ""string"" }
              }
            }
          }
        }
      }
    },
    ""status"": { 
      ""type"": ""string"",
      ""enum"": [""Draft"", ""Confirmed"", ""Running"", ""Completed"", ""Cancelled""]
    },
    ""createdAt"": { ""type"": ""string"", ""format"": ""date-time"" }
  }
}";
    }

    /// <summary>
    /// 尝试修复 JSON 字段名称和结构
    /// </summary>
    public static bool TryRepairTestPlanJson(JsonElement root, out JsonElement repairedElement, out string repairLog)
    {
        var repairs = new List<string>();
        repairLog = "";

        try
        {
            var repaired = RepairJsonElement(root, repairs);
            repairedElement = repaired;
            repairLog = repairs.Count > 0 ? string.Join("\n", repairs) : "无需修复";
            return true;
        }
        catch (Exception ex)
        {
            repairLog = $"修复失败: {ex.Message}";
            repairedElement = root;
            return false;
        }
    }

    private static JsonElement RepairJsonElement(JsonElement element, List<string> repairs)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            using var doc = JsonDocument.Parse("{}");
            var obj = doc.RootElement.Clone();
            var builder = new Dictionary<string, JsonElement>();

            foreach (var prop in element.EnumerateObject())
            {
                var fieldName = prop.Name;
                var correctedName = fieldName;

                // 检查字段名是否需要修正
                if (FieldNameMapping.TryGetValue(fieldName, out var mappedName))
                {
                    correctedName = mappedName;
                    repairs.Add($"字段修正: '{fieldName}' → '{correctedName}'");
                }

                // 递归修复嵌套对象和数组
                var repairedValue = RepairJsonElement(prop.Value, repairs);
                builder[correctedName] = repairedValue;
            }

            // 构建修复后的 JSON
            var json = JsonSerializer.Serialize(builder);
            using var repaired = JsonDocument.Parse(json);
            return repaired.RootElement.Clone();
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            var array = new List<JsonElement>();
            foreach (var item in element.EnumerateArray())
            {
                array.Add(RepairJsonElement(item, repairs));
            }

            var json = JsonSerializer.Serialize(array);
            using var repaired = JsonDocument.Parse(json);
            return repaired.RootElement.Clone();
        }

        return element.Clone();
    }

    /// <summary>
    /// 获取 JSON 结构诊断报告（显示 testplan JSON 和 TestModels 的字段对齐情况）
    /// </summary>
    public static string DiagnoseJsonStructure(string json)
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine("?? JSON 结构诊断报告");
        report.AppendLine("═══════════════════════════════════════════════════════");

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // 诊断顶层字段
            report.AppendLine("\n?? 顶层字段检查（TestPlan）:");
            var expectedTopLevel = new[] { "name", "description", "baseUrl", "steps", "apiPathPrefix", "status" };
            foreach (var field in expectedTopLevel)
            {
                var exists = root.TryGetProperty(field, out _);
                var icon = exists ? "?" : "?";
                report.AppendLine($"  {icon} {field}");
            }

            // 诊断 steps 字段
            if (root.TryGetProperty("steps", out var stepsEl) && stepsEl.ValueKind == JsonValueKind.Array)
            {
                report.AppendLine($"\n?? Steps 字段检查 (共 {stepsEl.GetArrayLength()} 步):");
                var expectedStepFields = new[] 
                { 
                    "stepNumber", "stepType", "description", "method", "url", "headers", 
                    "requestBody", "assertion", "variableExtractions", "mcpServiceName", "mcpToolName" 
                };

                int stepIdx = 0;
                foreach (var step in stepsEl.EnumerateArray())
                {
                    report.AppendLine($"\n  Step {stepIdx + 1}:");
                    foreach (var field in expectedStepFields)
                    {
                        var exists = step.ValueKind == JsonValueKind.Object && step.TryGetProperty(field, out _);
                        var icon = exists ? "?" : "·";
                        report.AppendLine($"    {icon} {field}");
                    }

                    // 检查 assertion 字段
                    if (step.ValueKind == JsonValueKind.Object && step.TryGetProperty("assertion", out var assertionEl) && assertionEl.ValueKind == JsonValueKind.Object)
                    {
                        report.AppendLine($"    └─ assertion 子字段:");
                        var assertionFields = new[] { "expectedStatusCode", "expectedResponseContains", "expectedFields" };
                        foreach (var field in assertionFields)
                        {
                            var exists = assertionEl.TryGetProperty(field, out _);
                            var icon = exists ? "?" : "·";
                            report.AppendLine($"       {icon} {field}");
                        }
                    }

                    // 检查 variableExtractions
                    if (step.ValueKind == JsonValueKind.Object && step.TryGetProperty("variableExtractions", out var varEl) && varEl.ValueKind == JsonValueKind.Array)
                    {
                        report.AppendLine($"    └─ variableExtractions 子字段:");
                        var varFields = new[] { "variableName", "jsonPath" };
                        foreach (var var in varEl.EnumerateArray())
                        {
                            if (var.ValueKind == JsonValueKind.Object)
                            {
                                foreach (var field in varFields)
                                {
                                    var exists = var.TryGetProperty(field, out _);
                                    var icon = exists ? "?" : "·";
                                    report.AppendLine($"       {icon} {field}");
                                }
                                break; // 只检查第一个
                            }
                        }
                    }

                    stepIdx++;
                    if (stepIdx >= 2) break; // 只显示前两步
                }

                if (stepsEl.GetArrayLength() > 2)
                {
                    report.AppendLine($"\n  ... 共 {stepsEl.GetArrayLength()} 步");
                }
            }

            report.AppendLine("\n═══════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            report.AppendLine($"? 诊断失败: {ex.Message}");
        }

        return report.ToString();
    }

    /// <summary>
    /// 验证 JSON 是否符合测试计划结构
    /// </summary>
    public static (bool isValid, List<string> errors) ValidateTestPlanStructure(string json)
    {
        var errors = new List<string>();

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                errors.Add("根元素必须是 JSON 对象");
                return (false, errors);
            }

            // 检查 steps 字段
            if (!root.TryGetProperty("steps", out var stepsEl) || stepsEl.ValueKind != JsonValueKind.Array)
            {
                errors.Add("缺少 steps 数组字段");
                return (false, errors);
            }

            if (stepsEl.GetArrayLength() == 0)
            {
                errors.Add("steps 数组为空");
                return (false, errors);
            }

            // 检查每个 step
            int stepIdx = 0;
            foreach (var step in stepsEl.EnumerateArray())
            {
                if (step.ValueKind != JsonValueKind.Object)
                {
                    errors.Add($"Step {stepIdx}: 必须是对象");
                    continue;
                }

                if (!step.TryGetProperty("stepNumber", out _))
                {
                    errors.Add($"Step {stepIdx}: 缺少 stepNumber");
                }

                var stepType = step.TryGetProperty("stepType", out var stEl) ? stEl.GetString() : "http";
                if (stepType == "http")
                {
                    if (!step.TryGetProperty("method", out _))
                    {
                        errors.Add($"Step {stepIdx}: HTTP 步骤缺少 method");
                    }
                    if (!step.TryGetProperty("url", out _))
                    {
                        errors.Add($"Step {stepIdx}: HTTP 步骤缺少 url");
                    }
                }
                else if (stepType == "mcp")
                {
                    if (!step.TryGetProperty("mcpServiceName", out _))
                    {
                        errors.Add($"Step {stepIdx}: MCP 步骤缺少 mcpServiceName");
                    }
                    if (!step.TryGetProperty("mcpToolName", out _))
                    {
                        errors.Add($"Step {stepIdx}: MCP 步骤缺少 mcpToolName");
                    }
                }

                stepIdx++;
            }

            return (errors.Count == 0, errors);
        }
        catch (JsonException ex)
        {
            errors.Add($"JSON 解析失败: {ex.Message}");
            return (false, errors);
        }
        catch (Exception ex)
        {
            errors.Add($"验证异常: {ex.Message}");
            return (false, errors);
        }
    }
}
