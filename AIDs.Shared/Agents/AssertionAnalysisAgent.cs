using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using System.Text.Json;

namespace AIDs.Shared.Shared.Agents;

/// <summary>
/// 断言分析 Agent - 专门用于测试断言失败时的字段映射分析和变量提取恢复
/// </summary>
public class AssertionAnalysisAgent
{
    private readonly IChatCompletionService _chatService;
    private readonly OpenAIPromptExecutionSettings _settings;

    public string ModelId { get; }

    public AssertionAnalysisAgent(string modelId, string apiKey, string endpoint)
    {
        ModelId = modelId;

        var builder = Kernel.CreateBuilder();
        builder.AddOpenAIChatCompletion(
            modelId: modelId,
            apiKey: apiKey,
            endpoint: new Uri(endpoint)
        );

        var kernel = builder.Build();
        _chatService = kernel.GetRequiredService<IChatCompletionService>();

        _settings = new OpenAIPromptExecutionSettings
        {
            Temperature = 0.1,
            MaxTokens = 500,
            ResponseFormat = "json_object"
        };
    }

    /// <summary>
    /// 建议字段映射或 JSONPath
    /// </summary>
    public async Task<string?> SuggestFieldMappingAsync(
        string responseText,
        string expectedContains,
        string expectedFieldsJson,
        int maxResponseLength = 2000,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(responseText))
        {
            return null;
        }

        var responsePreview = SafeSubstring(responseText, maxResponseLength);
        var history = new ChatHistory();

        history.AddSystemMessage("你是测试断言分析助手。根据期望字段/文本与实际响应，给出最可能的字段映射或 JSONPath 建议。仅返回 JSON 格式。");

        var userMessage = string.Join('\n', new[]
        {
            "请分析以下内容并返回 JSON：{\"suggestions\":[{\"expected\":\"...\",\"candidate\":\"...\",\"jsonPath\":\"$.field\"}],\"notes\":\"...\"}",
            "如果无法判断，返回 {\"suggestions\":[]}",
            string.Empty,
            $"期望包含文本：{expectedContains}",
            $"期望字段：{expectedFieldsJson}",
            $"响应：{responsePreview}"
        });

        history.AddUserMessage(userMessage);

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(200));

            var response = await _chatService.GetChatMessageContentAsync(
                history,
                _settings,
                cancellationToken: cts.Token
            );

            var text = response.Content?.Trim();
            return ExtractJsonBlock(text);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 建议变量提取的 JSONPath
    /// </summary>
    public async Task<string?> SuggestExtractionJsonPathAsync(
        string responseText,
        string variableName,
        string? originalJsonPath = null,
        int maxResponseLength = 2000,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(responseText) || string.IsNullOrWhiteSpace(variableName))
        {
            return null;
        }

        var responsePreview = SafeSubstring(responseText, maxResponseLength);
        var history = new ChatHistory();

        history.AddSystemMessage(@"你是测试变量提取助手。根据响应内容给出变量对应的 JSONPath。仅返回 JSON 格式。

匹配策略：
1. 如果提供了原始 JsonPath，优先基于它进行修正（如 $.token → $.cipherText）
2. 如果原始 JsonPath 为空，则根据变量名推断字段
3. 支持命名转换：token↔cipherText, userId↔user_id, snake_case↔camelCase");

        var userMessage = !string.IsNullOrWhiteSpace(originalJsonPath)
            ? string.Join('\n', new[]
            {
                "请分析以下内容并返回 JSON：{\"jsonPath\":\"$.field\",\"reasoning\":\"修正原因\"}",
                "如果无法判断，返回 {\"jsonPath\":null,\"reasoning\":\"原因\"}",
                string.Empty,
                $"变量名：{variableName}",
                $"原始路径（失败）：{originalJsonPath}",
                $"响应：{responsePreview}"
            })
            : string.Join('\n', new[]
            {
                "请分析以下内容并返回 JSON：{\"jsonPath\":\"$.field\",\"reasoning\":\"匹配原因\"}",
                "如果无法判断，返回 {\"jsonPath\":null,\"reasoning\":\"原因\"}",
                string.Empty,
                $"变量名：{variableName}",
                $"响应：{responsePreview}"
            });

        history.AddUserMessage(userMessage);

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(200));

            var response = await _chatService.GetChatMessageContentAsync(
                history,
                _settings,
                cancellationToken: cts.Token
            );

            var text = response.Content?.Trim();
            return ExtractJsonBlock(text);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch
        {
            return null;
        }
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

    private static string? ExtractJsonBlock(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var trimmed = text.TrimStart();
        if (trimmed.StartsWith("{"))
        {
            return trimmed;
        }

        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            return text.Substring(start, end - start + 1);
        }

        return null;
    }
}
