using System.Text.RegularExpressions;
using AIDs.Plugins.Dynamic;

namespace AIDs.Utilities;

internal static class ProgramUtilities
{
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

    public static string ResolveEnv(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;

        return Regex.Replace(input, @"\$\{([^}]+)\}", match =>
        {
            var varName = match.Groups[1].Value;
            return Environment.GetEnvironmentVariable(varName) ?? match.Value;
        });
    }

    public static void LogInfo(string tag, string message)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ??  [{tag}] {message}");
    }

    public static void LogSuccess(string tag, string message)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ? [{tag}] {message}");
    }

    public static void LogWarn(string tag, string message)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ??  [{tag}] {message}");
    }

    public static void LogError(string tag, string message)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ? [{tag}] {message}");
    }

    public static string TruncatePath(string path, int maxLength)
    {
        if (path.Length <= maxLength) return path;
        return "..." + path[^ (maxLength - 3)..];
    }
}
