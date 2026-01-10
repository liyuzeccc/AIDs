using System.Text.Json;
using AIDs.Testing.Models;
using System.Text.RegularExpressions;

namespace AIDs.Testing.Services;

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
        Directory.CreateDirectory(_storageDirectory);

        var planName = Path.GetFileNameWithoutExtension(planFilePath);
        var planFullPath = Path.GetFullPath(planFilePath);

        // 解决方案根目录（AppContext.BaseDirectory 通常在 bin/Debug/net10.0 下）
        var solutionRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var projectPath = Path.Combine(solutionRoot, "AIDs", "AIDs.csproj");

        // Windows .cmd
        var cmdPath = Path.Combine(_storageDirectory, planName + ".cmd");
        var cmdContent = @$"@echo off
cd /d ""{solutionRoot}""
dotnet run --project ""{projectPath}"" -- run-plan ""{planFullPath}""

";
        File.WriteAllText(cmdPath, cmdContent);

        // Unix .sh
        var shPath = Path.Combine(_storageDirectory, planName + ".sh");
        var escapedSolutionRoot = solutionRoot.Replace("\\", "/");
        var escapedProjectPath = projectPath.Replace("\\", "/");
        var escapedPlanPath = planFullPath.Replace("\\", "/");
        var shContent = @$"#!/bin/bash
cd ""{escapedSolutionRoot}""
dotnet run --project ""{escapedProjectPath}"" -- run-plan ""{escapedPlanPath}""
";
        File.WriteAllText(shPath, shContent);

        return (cmdPath, shPath);
    }

    private string ResolvePlanPath(string nameOrPath)
    {
        if (File.Exists(nameOrPath))
        {
            return Path.GetFullPath(nameOrPath);
        }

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