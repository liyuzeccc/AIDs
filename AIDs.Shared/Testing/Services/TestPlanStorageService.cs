using System.Text.Json;
using AIDs.Shared.Shared.Models;
using System.Text.RegularExpressions;

namespace AIDs.Shared.Testing.Services;

/// <summary>
/// Handles persistence of generated test plans so they can be reused without LLM regeneration.
/// </summary>
public sealed class TestPlanStorageService
{
    private readonly string _storageDirectory;

    public TestPlanStorageService(string baseDirectory)
    {
        _storageDirectory = Path.Combine(baseDirectory, "SavedTestPlans");
        Directory.CreateDirectory(_storageDirectory);
    }

    public string StorageDirectory => _storageDirectory;

    public async Task<string> SavePlanJsonAsync(string testPlanJson, string? planName = null)
    {
        var safeName = GetSafeName(planName ?? ExtractPlanName(testPlanJson) ?? $"plan-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}");
        var filePath = Path.Combine(_storageDirectory, safeName + ".json");
        await File.WriteAllTextAsync(filePath, testPlanJson);
        return filePath;
    }

    public async Task<string> LoadPlanJsonAsync(string nameOrPath)
    {
        var filePath = ResolvePlanPath(nameOrPath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"找不到测试计划文件: {filePath}");
        }

        return await File.ReadAllTextAsync(filePath);
    }

    public IEnumerable<string> ListPlans()
    {
        return Directory.EnumerateFiles(_storageDirectory, "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(n => n);
    }

    public (string cmdPath, string shPath) GenerateRunnerScripts(string planFilePath)
    {
        return (string.Empty, string.Empty);
    }

    private string ResolvePlanPath(string nameOrPath)
    {
        // 1. 如果是绝对路径且存在，直接返回
        if (Path.IsPathRooted(nameOrPath) && File.Exists(nameOrPath))
        {
            return Path.GetFullPath(nameOrPath);
        }

        // 2. 尝试作为相对路径（相对于当前工作目录）
        var relativePath = Path.Combine(Directory.GetCurrentDirectory(), nameOrPath);
        if (File.Exists(relativePath))
        {
            return Path.GetFullPath(relativePath);
        }

        // 3. 如果相对路径不带扩展名，尝试添加 .json
        if (!nameOrPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            var relativeWithJson = relativePath + ".json";
            if (File.Exists(relativeWithJson))
            {
                return Path.GetFullPath(relativeWithJson);
            }
        }

        // 4. 作为计划名称，在存储目录中查找
        var withJson = nameOrPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? nameOrPath
            : nameOrPath + ".json";

        return Path.Combine(_storageDirectory, withJson);
    }

    private static string? ExtractPlanName(string testPlanJson)
    {
        try
        {
            var doc = JsonDocument.Parse(testPlanJson);
            if (doc.RootElement.TryGetProperty("name", out var nameProp))
            {
                return nameProp.GetString();
            }
        }
        catch
        {
            // ignore parsing errors
        }

        return null;
    }

    private static string GetSafeName(string name)
    {
        // 只保留英文、数字、下划线、短横，禁止中文及特殊符号
        var filtered = new string(name.Select(ch =>
            char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '-'
        ).ToArray());

        // 合并重复的短横，去掉首尾短横
        filtered = Regex.Replace(filtered, "-+", "-").Trim('-');

        if (string.IsNullOrWhiteSpace(filtered))
        {
            filtered = $"plan-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}";
        }

        return filtered;
    }
}