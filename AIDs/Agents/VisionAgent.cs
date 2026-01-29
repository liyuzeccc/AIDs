using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace AIDs.Agents;

/// <summary>
/// 视觉提取 Agent - 使用千问多模态模型进行纯文本提取
/// 仅负责将图片中的文字、数字、表格等可见内容转换为文本，不进行任何推理或分析
/// </summary>
public sealed class VisionAgent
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
            Temperature = 0.1,  // 降低温度，提高提取准确性
            MaxTokens = 2000
        };
    }

    /// <summary>
    /// 从图片中提取纯文本内容，不进行任何推理或分析
    /// </summary>
    public async Task<string> AnalyzeImageAsync(string imagePath, string? prompt = null, CancellationToken cancellationToken = default)
    {
        ValidateImage(imagePath);

        var bytes = await File.ReadAllBytesAsync(imagePath, cancellationToken);
        var mimeType = GetMimeType(imagePath);
        
        var systemPrompt = @"你是一个专业的 OCR 文本提取工具。你的任务是**仅提取**图片中的可见内容，不做任何推理、分析、解释或总结。

提取规则：
1. **逐字逐句**提取所有可见的文字、数字、符号
2. 保持原始格式：标题、段落、列表、表格等结构
3. 如有表格，使用 Markdown 表格格式还原
4. 如有代码或 JSON，使用代码块格式还原
5. **禁止**添加任何说明、注释、总结或推理

输出要求：
- 只输出提取的文本内容
- 不要添加 ""这是..."" ""图片显示..."" 等描述性语言
- 不要解释内容的含义或用途
- 不要推断缺失的信息";

        var userPrompt = prompt ?? "提取图片中的所有文本内容，保持原始格式。";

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
            throw new InvalidOperationException($"图像文本提取失败: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 从图片中提取文本（针对 API 测试场景的结构化提取）
    /// </summary>
    public async Task<string> ExtractTestRequirementAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        var prompt = @"提取图片中的所有文本内容，按原样输出。

特别注意以下内容（如有）：
- 接口路径（URL）
- HTTP 方法（GET/POST/PUT/DELETE 等）
- 参数名称和值
- 请求体 JSON
- 响应体 JSON
- 表单字段
- 表格数据
- 错误信息

要求：
1. 逐字提取，不要遗漏任何文字、数字、符号
2. 保持原始结构和格式
3. 不要添加任何解释或说明
4. 不要推测图片的用途或含义";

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
            throw new InvalidOperationException($"图片过大（{fileInfo.Length / 1024.0 / 1024.0:F1}MB），请压缩后重试（<= 4MB）");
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
