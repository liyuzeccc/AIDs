using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace AIDs.Agents;

/// <summary>
/// 视觉理解 Agent - 使用千问多模态模型处理图片识别
/// 将图片内容转换为文字描述，供主 Agent 处理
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
            Temperature = 0.3,
            MaxTokens = 2000
        };
    }

    /// <summary>
    /// 分析图片并返回文字描述
    /// </summary>
    public async Task<string> AnalyzeImageAsync(string imagePath, string? prompt = null, CancellationToken cancellationToken = default)
    {
        ValidateImage(imagePath);

        var bytes = await File.ReadAllBytesAsync(imagePath, cancellationToken);
        var mimeType = GetMimeType(imagePath);
        
        var systemPrompt = @"你是一个专业的图像分析助手。请仔细分析用户提供的图片，并提供详细、准确的文字描述。

分析要点：
1. 描述图片的主要内容和场景
2. 识别图片中的文字、数字、表格等信息
3. 如果是截图，识别界面元素、按钮、输入框等
4. 如果是文档/表单，提取关键字段和数据
5. 如果是 API 文档或代码，提取接口信息、参数等

输出格式：
- 使用清晰的结构化描述
- 如有表格数据，使用 Markdown 表格格式
- 如有代码或 JSON，使用代码块格式";

        var userPrompt = prompt ?? "请详细描述这张图片的内容，提取所有可见的文字和关键信息。";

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
            throw new InvalidOperationException($"图像分析失败: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 从图片中提取测试需求（专门针对 API 测试场景优化）
    /// </summary>
    public async Task<string> ExtractTestRequirementAsync(string imagePath, CancellationToken cancellationToken = default)
    {
        var prompt = @"请分析这张图片，提取与 API 测试相关的信息：

1. 如果是 API 文档截图：
   - 接口路径（URL）
   - 请求方法（GET/POST/PUT/DELETE等）
   - 请求参数和请求体
   - 响应示例
   
2. 如果是测试用例截图：
   - 测试步骤
   - 测试数据
   - 预期结果
   
3. 如果是错误截图：
   - 错误信息
   - 状态码
   - 可能的原因

4. 如果是表单/界面截图：
   - 字段名称
   - 输入类型
   - 必填项标识

请以结构化的文字输出，便于后续生成测试计划。";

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
