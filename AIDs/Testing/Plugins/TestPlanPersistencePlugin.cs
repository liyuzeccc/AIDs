using System.Text.Json;
using AIDs.Testing.Models;
using AIDs.Testing.Services;
using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace AIDs.Testing.Plugins;

/// <summary>
/// Plugin responsible for persisting generated test plans and generating reusable runner scripts.
/// </summary>
public sealed class TestPlanPersistencePlugin
{
    private readonly TestPlanStorageService _storageService;

    public TestPlanPersistencePlugin(TestPlanStorageService storageService)
    {
        _storageService = storageService;
    }

    [KernelFunction, Description("将测试计划保存为 JSON 文件，以便未来直接执行")]
    public async Task<string> SaveTestPlanAsync(
        [Description("测试计划 JSON 内容")] string testPlanJson,
        [Description("可选：保存的文件名（不含扩展名）")] string? planName = null)
    {
        var filePath = await _storageService.SavePlanJsonAsync(testPlanJson, planName);
        return JsonSerializer.Serialize(new
        {
            message = "? 测试计划已保存",
            filePath
        });
    }

    [KernelFunction, Description("为测试计划生成可直接执行的脚本 (cmd/sh)，下次无需调用大模型即可运行")]
    public async Task<string> GenerateRunnerScriptsAsync(
        [Description("测试计划 JSON 内容")] string testPlanJson,
        [Description("可选：脚本名称")] string? scriptName = null)
    {
        var filePath = await _storageService.SavePlanJsonAsync(testPlanJson, scriptName);
        var scripts = _storageService.GenerateRunnerScripts(filePath);

        return JsonSerializer.Serialize(new
        {
            message = "? 已生成运行脚本，可重复执行",
            planPath = filePath,
            cmdScript = scripts.cmdPath,
            shScript = scripts.shPath,
            usage = "在脚本所在目录执行 .cmd 或 .sh，即可运行保存的测试计划"
        });
    }

    [KernelFunction, Description("列出现有的测试计划名称")]
    public string ListSavedPlans()
    {
        var plans = _storageService.ListPlans().ToList();
        if (plans.Count == 0)
        {
            return "尚未保存测试计划";
        }

        return "已保存的测试计划：\n" + string.Join("\n", plans);
    }
}
