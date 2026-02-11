using System.Text.RegularExpressions;
using AIDs.Shared.Shared.Configuration;

namespace AIDs.Shared.Shared.Utilities;

/// <summary>
/// 程序工具类 - 提供通用的配置和日志功能
/// </summary>
public static class ProgramUtilities
{
    /// <summary>
    /// 解析配置中的环境变量
    /// </summary>
    public static void ResolveEnvVariables(AgentConfig config)
    {
        config.MainModel.ApiKey = ResolveEnv(config.MainModel.ApiKey);
        if (config.VisionModel != null)
        {
            config.VisionModel.ApiKey = ResolveEnv(config.VisionModel.ApiKey);
        }
        if (config.EmbeddingModel != null)
        {
            config.EmbeddingModel.ApiKey = ResolveEnv(config.EmbeddingModel.ApiKey);
            config.EmbeddingModel.Endpoint = ResolveEnv(config.EmbeddingModel.Endpoint);
        }
        if (config.Milvus != null)
        {
            config.Milvus.Endpoint = ResolveEnv(config.Milvus.Endpoint);
            if (config.Milvus.Username != null)
            {
                config.Milvus.Username = ResolveEnv(config.Milvus.Username);
            }
            if (config.Milvus.Password != null)
            {
                config.Milvus.Password = ResolveEnv(config.Milvus.Password);
            }
        }
    }

    /// <summary>
    /// 解析字符串中的环境变量引用 ${VAR_NAME}
    /// </summary>
    public static string ResolveEnv(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;

        return Regex.Replace(input, @"\$\{([^}]+)\}", match =>
        {
            var varName = match.Groups[1].Value;
            return Environment.GetEnvironmentVariable(varName) ?? match.Value;
        });
    }

    /// <summary>
    /// 打印信息级别日志
    /// </summary>
    public static void LogInfo(string tag, string message)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ℹ️  [{tag}] {message}");
    }

    /// <summary>
    /// 打印成功级别日志
    /// </summary>
    public static void LogSuccess(string tag, string message)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ✅ [{tag}] {message}");
    }

    /// <summary>
    /// 打印警告级别日志
    /// </summary>
    public static void LogWarn(string tag, string message)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ⚠️  [{tag}] {message}");
    }

    /// <summary>
    /// 打印错误级别日志
    /// </summary>
    public static void LogError(string tag, string message)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ❌ [{tag}] {message}");
    }

    /// <summary>
    /// 截断路径字符串，超过最大长度时用 ... 替代
    /// </summary>
    public static string TruncatePath(string path, int maxLength)
    {
        if (path.Length <= maxLength) return path;
        return "..." + path[^ (maxLength - 3)..];
    }
}
