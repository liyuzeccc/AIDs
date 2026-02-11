using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace AIDs.Shared.Shared.Agents;

/// <summary>
/// 视觉识别 Agent - 使用千问视觉模态模型进行图片文本识别
/// 支持从图片中提取表格、表单、表单等信息转换为文本，支持任何自然语言提示
/// </summary>
public class VisionAgent
{
    private readonly IChatCompletionService _chatService;
    private readonly OpenAIPromptExecutionSettings _settings;
    
    public string ModelId { get; }
    
    private const string DEFAULT_MODEL_ID = "qwen-vl-plus";
    private const string DASHSCOPE_ENDPOINT = "https://dashscope.aliyuncs.com/compatible-mode/v1";
    private const long MAX_IMAGE_BYTES = 4 * 1024 * 1024; // 4MB

    public VisionAgent(string modelId, string apiKey)
    {
        ModelId = modelId;
        
        var builder = Kernel.CreateBuilder();
        builder.AddOpenAIChatCompletion(
            modelId: modelId,
            apiKey: apiKey,
            endpoint: new Uri(DASHSCOPE_ENDPOINT)
        );
        
        var kernel = builder.Build();
        _chatService = kernel.GetRequiredService<IChatCompletionService>();
        
        _settings = new OpenAIPromptExecutionSettings
        {
            Temperature = 0.1,  // 降低温度，提高识别准确度
            MaxTokens = 2000
        };
    }

    /// <summary>
    /// 对图片进行识别，提取图片中的文本内容，支持任何自然语言提示
    /// </summary>
    public async Task<string> AnalyzeImageAsync(string imagePath, string? prompt = null, CancellationToken cancellationToken = default)
    {
        ValidateImage(imagePath);

        var bytes = await File.ReadAllBytesAsync(imagePath, cancellationToken);
        var mimeType = GetMimeType(imagePath);
        
        var systemPrompt = @"作为一位专业的 OCR 文本识别分析师。你需要**精准提取**图片中的可读内容，排除任何干扰和虚假内容。

提取要求
1. **全面覆盖**：提取所有可读的字符、数字、单位
2. 保持原始格式：保留段落、缩进、表格、列表和复杂结构
3. 使用列表时使用 Markdown 语法，原文
4. 遇到数据用 JSON，使用官方格式，原文
5. **禁止**添加任何说明注释、解读、概括总结

要求
- 只能提取图片中的文本内容
- 不要说图片显示等前缀修饰
- 不要编造缺失内容
- 不要推测数据的准确信息";

        var userPrompt = prompt ?? "提取图片中的所有文本内容，保留原始格式。";

        var history = new ChatHistory();
        history.AddSystemMessage(systemPrompt);
        
        var items = new ChatMessageContentItemCollection
        {
            new TextContent(userPrompt),
            new ImageContent { Data = new BinaryData(bytes), MimeType = mimeType }
        };
        history.Add(new ChatMessageContent(AuthorRole.User, items));

        try
        {
            var response = await _chatService.GetChatMessageContentAsync(
                history, 
                _settings, 
                cancellationToken: cancellationToken
            );
            
            return response.Content ?? "无法识别图片内容";
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"图片文本识别失败: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 对图片进行识别，提取文本内容后 API 文档格式的结构化数据提取。
    /// </summary>
    public async Task<string> ExtractTestRequirementAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        var prompt = @"提取图片中的测试文本内容，按原始文档

关注重点，其中包括：
- 接口路径和URL。
- HTTP 方式（GET/POST/PUT/DELETE 等）。
- 请求参数和值
- 请求示例 JSON
- 响应 JSON
- 缓存字段
- 特殊场景
- 异常信息

要求
1. 精确提取所有必要内容，无论是否有表格、列表、缩进
2. 保留原始结构和格式
3. 不要添加任何解释或说明
4. 不要修改图片中给出的信息;";

        return await AnalyzeImageAsync(imagePath, prompt, cancellationToken);
    }

    private static void ValidateImage(string imagePath)
    {
        if (!File.Exists(imagePath))
        {
            throw new FileNotFoundException("图片文件不存在", imagePath);
        }

        var fileInfo = new FileInfo(imagePath);
        if (fileInfo.Length > MAX_IMAGE_BYTES)
        {
            throw new InvalidOperationException($"图片大小{fileInfo.Length / 1024.0 / 1024.0:F1}MB超过限制，请压缩或重试。<= 4MB）");
        }

        var ext = Path.GetExtension(imagePath).ToLowerInvariant();
        var supportedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp" };
        if (!supportedExtensions.Contains(ext))
        {
            throw new InvalidOperationException($"不支持的图片格式: {ext}");
        }
    }

    private static string GetMimeType(string filePath)
    {
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        return ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            _ => "application/octet-stream"
        };
    }
}
