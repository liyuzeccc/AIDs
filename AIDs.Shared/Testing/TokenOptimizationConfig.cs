namespace AIDs.Shared.Testing;

/// <summary>
/// Token 优化配置
/// </summary>
public static class TokenOptimizationConfig
{
    /// <summary>
    /// 最大历史消息轮数（每轮=1个用户消息+1个助手消息）
    /// 默认: 6轮 ≈ 12,000-18,000 tokens
    /// </summary>
    public static int MaxHistoryRounds { get; set; } = 6;

    /// <summary>
    /// 清理后保留的最近消息轮数
    /// 默认: 2轮 ≈ 4,000-6,000 tokens
    /// </summary>
    public static int KeepRecentRounds { get; set; } = 2;

    /// <summary>
    /// 每个响应的最大 Token 数
    /// 默认: 1500 tokens
    /// </summary>
    public static int MaxResponseTokens { get; set; } = 1500;

    /// <summary>
    /// API 文档最大端点数量
    /// 默认: 20个端点
    /// </summary>
    public static int MaxApiEndpoints { get; set; } = 20;

    /// <summary>
    /// 是否启用调试日志（会增加输出）
    /// 默认: false
    /// </summary>
    public static bool EnableDebugLogging { get; set; } = false;

    /// <summary>
    /// 是否精简测试计划显示
    /// 默认: true（折叠详细信息）
    /// </summary>
    public static bool CompactTestPlanDisplay { get; set; } = true;

    /// <summary>
    /// 估算当前配置下的 Token 消耗
    /// </summary>
    public static string GetEstimatedTokenUsage()
    {
        var systemMsg = 150;  // 精简后的 System Message
        var perRound = 2500;  // 平均每轮对话
        var maxTotal = systemMsg + (MaxHistoryRounds * perRound);
        
        return $@"
Token 消耗估算：
- System Message: ~{systemMsg} tokens
- 每轮对话: ~{perRound} tokens
- 最大历史: {MaxHistoryRounds} 轮
- 估算总计: ~{maxTotal:N0} tokens
- 模型限制: 131,072 tokens
- 安全余量: {131072 - maxTotal:N0} tokens ({(131072 - maxTotal) * 100.0 / 131072:F1}%)
";
    }
}
