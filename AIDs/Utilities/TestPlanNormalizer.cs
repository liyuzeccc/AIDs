using System.Text.Json;
using System.Text.Json.Serialization;
using AIDs.Testing.Models;

namespace AIDs.Utilities;

internal static class TestPlanNormalizer
{
    public static bool TryNormalizeTestPlanJson(string input, JsonSerializerOptions serializerOptions, out string normalizedJson, out string errorReason)
    {
        normalizedJson = string.Empty;
        errorReason = string.Empty;

        var debugMode = Environment.GetEnvironmentVariable("DEBUG_MODE") == "true";
        var originalInput = input ?? string.Empty;
        string Preview(string s, int max = 200)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var text = s.Replace("\r", " ").Replace("\n", " ");
            return text.Length <= max ? text : text[..max] + "...";
        }
        if (debugMode)
        {
            Console.WriteLine($"[调试] TryNormalizeTestPlanJson: 原始输入长度={input?.Length ?? 0}");
            Console.WriteLine($"[调试] TryNormalizeTestPlanJson: 原始输入预览={Preview(input)}");
        }

        if (string.IsNullOrWhiteSpace(input))
        {
            errorReason = "输入为空";
            if (debugMode) Console.WriteLine("[调试] TryNormalizeTestPlanJson: 输入为空");
            return false;
        }

        // 优先从 markdown 代码块中提取（可能存在多个代码块）
        static bool ContainsToken(string text, string token)
            => text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;

        var fencedBlocks = new List<string>();
        var searchIndex = 0;
        while (true)
        {
            var start = input.IndexOf("```", searchIndex, StringComparison.Ordinal);
            if (start < 0) break;
            var end = input.IndexOf("```", start + 3, StringComparison.Ordinal);
            if (end <= start) break;

            var fenced = input.Substring(start + 3, end - (start + 3));
            fenced = fenced.TrimStart('\r', '\n').Trim();
            if (fenced.StartsWith("json", StringComparison.OrdinalIgnoreCase))
            {
                fenced = fenced[4..].Trim();
            }
            if (!string.IsNullOrWhiteSpace(fenced))
            {
                fencedBlocks.Add(fenced);
            }

            searchIndex = end + 3;
        }

        if (fencedBlocks.Count > 0)
        {
            var bestIndex = -1;
            var bestScore = int.MinValue;

            for (var i = 0; i < fencedBlocks.Count; i++)
            {
                var block = fencedBlocks[i];
                var score = 0;
            var hasJsonBrace = block.IndexOf('{') >= 0 && block.LastIndexOf('}') > block.IndexOf('{');
            if (hasJsonBrace) score += 2;

                if (ContainsToken(block, "\"steps\"")) score += 3;
                if (ContainsToken(block, "\"testcases\"") || ContainsToken(block, "\"testCases\"")) score += 3;
                if (ContainsToken(block, "\"testPlan\"")) score += 2;
                if (ContainsToken(block, "\"stepNumber\"")) score += 1;

                // OpenAPI 文档特征（降低优先级）
                if (ContainsToken(block, "\"openapi\"")) score -= 4;
                if (ContainsToken(block, "\"paths\"") && ContainsToken(block, "\"servers\"")) score -= 2;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            var selectedIndex = bestIndex >= 0 ? bestIndex : fencedBlocks.Count - 1;
            input = fencedBlocks[selectedIndex];

            if (debugMode)
            {
                Console.WriteLine($"[调试] TryNormalizeTestPlanJson: 检测到围栏代码块数量={fencedBlocks.Count}");
                Console.WriteLine($"[调试] TryNormalizeTestPlanJson: 选择围栏索引={selectedIndex}, score={bestScore}");
                Console.WriteLine($"[调试] TryNormalizeTestPlanJson: 围栏内容预览={Preview(input)}");
            }
        }

        var jsonStart = input.IndexOf('{');
        var jsonEnd = input.LastIndexOf('}');
        if (debugMode)
        {
            Console.WriteLine($"[调试] TryNormalizeTestPlanJson: JSON 边界 start={jsonStart}, end={jsonEnd}");
        }
        if (jsonStart < 0 && fencedBlocks.Count > 0)
        {
            // 围栏块非 JSON，回退到原始输入再尝试一次
            jsonStart = originalInput.IndexOf('{');
            jsonEnd = originalInput.LastIndexOf('}');
            if (debugMode)
            {
                Console.WriteLine($"[调试] TryNormalizeTestPlanJson: 回退原始输入 JSON 边界 start={jsonStart}, end={jsonEnd}");
            }
            input = originalInput;
        }
        if (jsonStart < 0 || jsonEnd <= jsonStart)
        {
            errorReason = "未找到 JSON 对象边界";
            if (debugMode) Console.WriteLine("[调试] TryNormalizeTestPlanJson: 未找到 JSON 对象边界");
            return false;
        }

        var candidate = input.Substring(jsonStart, jsonEnd - jsonStart + 1);
        candidate = candidate.Trim();
        candidate = candidate.TrimStart('\uFEFF');
        if (debugMode)
        {
            Console.WriteLine($"[调试] TryNormalizeTestPlanJson: candidate 长度={candidate.Length}");
            Console.WriteLine($"[调试] TryNormalizeTestPlanJson: candidate 预览={Preview(candidate)}");
        }

        var parseOptions = new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip
        };

        try
        {
            using (var outer = JsonDocument.Parse(candidate, parseOptions))
            {
                if (outer.RootElement.ValueKind == JsonValueKind.Object
                    && outer.RootElement.TryGetProperty("testPlan", out var tp)
                    && tp.ValueKind == JsonValueKind.Object)
                {
                    candidate = tp.GetRawText();
                }
            }

            // 第二步：验证结构（不做自动字段修复，严格按 TestModels）
            var (isValid, validationErrors) = TestPlanSchemaValidator.ValidateTestPlanStructure(candidate);
            if (!isValid && validationErrors.Count > 0)
            {
                if (debugMode)
                {
                    Console.WriteLine($"[警告] 结构验证失败:\n{string.Join("\n", validationErrors)}");
                }
            }

            // 修正非法 status
            try
            {
                using var statusDoc = JsonDocument.Parse(candidate, parseOptions);
                if (statusDoc.RootElement.ValueKind == JsonValueKind.Object
                    && statusDoc.RootElement.TryGetProperty("status", out var stEl)
                    && !IsValidStatus(stEl))
                {
                    var obj = JsonSerializer.Deserialize<Dictionary<string, object?>>(candidate, serializerOptions) ?? new();
                    obj["status"] = TestPlanStatus.Draft;
                    candidate = JsonSerializer.Serialize(obj, serializerOptions);
                    if (debugMode) Console.WriteLine("[调试] status 非法，已回落为 Draft");
                }
            }
            catch
            {
                // ignore
            }

            var plan = JsonSerializer.Deserialize<TestPlan>(candidate, serializerOptions);
            if (plan?.Steps is { Count: > 0 })
            {
                normalizedJson = JsonSerializer.Serialize(plan, serializerOptions);
                return true;
            }

            using var doc = JsonDocument.Parse(candidate, parseOptions);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                errorReason = "根元素不是 JSON 对象";
                return false;
            }

            var rootObj = doc.RootElement;

            string? casesPropName = null;
            foreach (var name in new[] { "steps", "testCases", "testcases", "test_cases", "test-cases" })
            {
                if (rootObj.TryGetProperty(name, out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    casesPropName = name;
                    break;
                }
            }

            if (casesPropName == null)
            {
                errorReason = "未找到 steps 或 testCases 数组";
                return false;
            }

            var steps = new List<Dictionary<string, object?>>();
            var casesArray = rootObj.GetProperty(casesPropName);
            var stepNumber = 1;

            foreach (var tc in casesArray.EnumerateArray())
            {
                if (tc.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var endpoint = tc.TryGetProperty("endpoint", out var ep) ? ep.GetString() : null;
                var method = tc.TryGetProperty("method", out var m) ? m.GetString() : null;

                List<string>? expectedResults = null;
                if (tc.TryGetProperty("expectedResults", out var er) && er.ValueKind == JsonValueKind.Array)
                {
                    expectedResults = er.EnumerateArray()
                        .Where(x => x.ValueKind == JsonValueKind.String)
                        .Select(x => x.GetString())
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .Cast<string>()
                        .ToList();
                }

                if (tc.TryGetProperty("testSteps", out var testSteps) && testSteps.ValueKind == JsonValueKind.Array)
                {
                    foreach (var ts in testSteps.EnumerateArray())
                    {
                        if (ts.ValueKind != JsonValueKind.Object)
                        {
                            continue;
                        }

                        int currentStepNumber;
                        if (ts.TryGetProperty("step", out var stp) && stp.ValueKind == JsonValueKind.Number && stp.TryGetInt32(out var stpInt))
                        {
                            currentStepNumber = stpInt;
                        }
                        else
                        {
                            currentStepNumber = stepNumber;
                        }

                        var actionText = ts.TryGetProperty("action", out var act) ? act.GetString() : null;
                        var expectedText = ts.TryGetProperty("expected", out var exp) ? exp.GetString() : null;

                        var inferredMethod = method;
                        if (!string.IsNullOrWhiteSpace(actionText))
                        {
                            foreach (var verb in new[] { "GET", "POST", "PUT", "DELETE", "PATCH" })
                            {
                                if (string.IsNullOrEmpty(inferredMethod) && actionText.Contains(verb, StringComparison.OrdinalIgnoreCase))
                                {
                                    inferredMethod = verb;
                                    break;
                                }
                            }
                        }

                        var desc = actionText;
                        if (string.IsNullOrWhiteSpace(desc))
                        {
                            desc = tc.TryGetProperty("description", out var tcd) ? tcd.GetString() : "";
                        }

                        var stepObj = new Dictionary<string, object?>
                        {
                            ["stepNumber"] = currentStepNumber,
                            ["stepType"] = "http",
                            ["description"] = desc ?? "",
                            ["method"] = inferredMethod ?? "GET",
                            ["url"] = endpoint ?? (tc.TryGetProperty("url", out var u) ? u.GetString() : "") ?? "",
                        };

                        if (expectedResults is { Count: > 0 })
                        {
                            stepObj["expected"] = new Dictionary<string, object?>
                            {
                                ["statusCode"] = 200,
                                ["responseContains"] = expectedResults
                            };
                        }
                        else if (!string.IsNullOrWhiteSpace(expectedText))
                        {
                            stepObj["assertion"] = new Dictionary<string, object?>
                            {
                                ["expectedStatusCode"] = 200,
                                ["expectedResponseContains"] = expectedText
                            };
                        }

                        steps.Add(stepObj);

                        if (!(ts.TryGetProperty("step", out var stp2) && stp2.ValueKind == JsonValueKind.Number))
                        {
                            stepNumber++;
                        }
                    }
                }
                else
                {
                    var stepObj = new Dictionary<string, object?>
                    {
                        ["stepNumber"] = stepNumber++,
                        ["stepType"] = "http",
                        ["description"] = tc.TryGetProperty("description", out var d) ? d.GetString() : "",
                        ["method"] = method ?? "GET",
                        ["url"] = endpoint ?? "",
                    };

                    if (expectedResults is { Count: > 0 })
                    {
                        stepObj["expected"] = new Dictionary<string, object?>
                        {
                            ["statusCode"] = 200,
                            ["responseContains"] = expectedResults
                        };
                    }

                    steps.Add(stepObj);
                }
            }

            TestPlanStatus statusValue = TestPlanStatus.Draft;
            if (rootObj.TryGetProperty("status", out var stProp) && IsValidStatus(stProp))
            {
                if (stProp.ValueKind == JsonValueKind.String && Enum.TryParse<TestPlanStatus>(stProp.GetString(), true, out var parsed))
                {
                    statusValue = parsed;
                }
                else if (stProp.ValueKind == JsonValueKind.Number && stProp.TryGetInt32(out var stInt) && Enum.IsDefined(typeof(TestPlanStatus), stInt))
                {
                    statusValue = (TestPlanStatus)stInt;
                }
            }

            var normalizedObj = new Dictionary<string, object?>
            {
                ["id"] = Guid.NewGuid().ToString("N"),
                ["name"] = rootObj.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : "测试计划",
                ["description"] = rootObj.TryGetProperty("description", out var descProp) ? descProp.GetString() : "",
                ["baseUrl"] = rootObj.TryGetProperty("baseUrl", out var buProp) ? buProp.GetString() : "",
                ["apiPathPrefix"] = rootObj.TryGetProperty("apiPathPrefix", out var apProp) ? apProp.GetString() : null,
                ["originalApiPathPrefix"] = rootObj.TryGetProperty("originalApiPathPrefix", out var oapProp) ? oapProp.GetString() : null,
                ["steps"] = steps,
                ["status"] = statusValue,
                ["createdAt"] = DateTimeOffset.UtcNow
            };

            var normalizedCandidate = JsonSerializer.Serialize(normalizedObj, serializerOptions);
            plan = JsonSerializer.Deserialize<TestPlan>(normalizedCandidate, serializerOptions);
            if (plan?.Steps is { Count: > 0 })
            {
                normalizedJson = JsonSerializer.Serialize(plan, serializerOptions);
                return true;
            }

            errorReason = "转换后仍无法反序列化为 TestPlan";
        }
        catch (Exception ex)
        {
            errorReason = ex.Message;
            if (debugMode) Console.WriteLine($"[调试] TryNormalizeTestPlanJson: 规范化异常 - {ex.Message}");
            return false;
        }

        if (debugMode) Console.WriteLine("[调试] TryNormalizeTestPlanJson: 规范化失败（无法生成可反序列化的 TestPlan.steps）");
        return false;
    }

    private static bool IsValidStatus(JsonElement statusEl)
    {
        if (statusEl.ValueKind == JsonValueKind.String)
        {
            var s = statusEl.GetString();
            return Enum.TryParse<TestPlanStatus>(s, true, out _);
        }
        if (statusEl.ValueKind == JsonValueKind.Number && statusEl.TryGetInt32(out var i))
        {
            return i >= 0 && i <= (int)TestPlanStatus.Cancelled;
        }
        return false;
    }
}
