using AIDs.Shared.Shared.Models;
using AIDs.Shared.Shared.Utilities;
using AIDs.Shared.Testing.Plugins;
using AIDs.Shared.Testing.Services;
using System.Text.Json;

namespace AIDs.Shared.Shared.Utilities;

public static class PlanExecution
{
    public static async Task ExecuteSavedPlanAsync(
        string identifier,
        TestPlanStorageService planStorageService,
        TestExecutorPlugin testExecutorPlugin,
        JsonSerializerOptions serializerOptions)
    {
        try
        {
            ProgramUtilities.LogInfo("执行", $"加载测试文件: {identifier}");
            var planJson = await planStorageService.LoadPlanJsonAsync(identifier);

            if (!TestPlanNormalizer.TryNormalizeTestPlanJson(planJson, serializerOptions, out var normalizedPlanJson, out var normalizeError))
            {
                ProgramUtilities.LogError("执行", $"测试计划文件不是有效的 TestPlan JSON（或 steps 缺失/不匹配）：{normalizeError}");

                var debugMode = Environment.GetEnvironmentVariable("DEBUG_MODE") == "true";
                if (debugMode)
                {
                    var preview = planJson.Length > 800 ? planJson[..800] + "..." : planJson;
                    Console.WriteLine("[调试] 原始计划内容预览(前800字符):");
                    Console.WriteLine(preview);
                }

                return;
            }

            var plan = JsonSerializer.Deserialize<TestPlan>(normalizedPlanJson, serializerOptions);
            if (plan == null)
            {
                ProgramUtilities.LogError("执行", "无法解析测试计划文件");
                return;
            }

            plan.Status = TestPlanStatus.Confirmed;
            var confirmedJson = JsonSerializer.Serialize(plan, serializerOptions);

            ProgramUtilities.LogInfo("执行", "正在执行测试计划...");
            Console.WriteLine();
            var report = await testExecutorPlugin.ExecuteTestPlan(confirmedJson);
            Console.WriteLine(report);
        }
        catch (Exception ex)
        {
            ProgramUtilities.LogError("执行", $"无法执行测试计划: {ex.Message}");
        }
    }

    public static void ShowHelp()
    {
        Console.WriteLine();
        Console.WriteLine("┌──────────────────────────────────────────────────────────────┐");
        Console.WriteLine("│                        帮助信息                               │");
        Console.WriteLine("├──────────────────────────────────────────────────────────────┤");
        Console.WriteLine("│                                                              │");
        Console.WriteLine("│  ?? 对话命令:                                                 │");
        Console.WriteLine("│     直接输入测试需求，如：\"测试登录功能\"                      │");
        Console.WriteLine("│                                                              │");
        Console.WriteLine("│  ???  图片分析:                                                │");
        Console.WriteLine("│     img <路径>           分析图片内容                         │");
        Console.WriteLine("│     img <路径> <描述>    带提示词分析图片                     │");
        Console.WriteLine("│                                                              │");
        Console.WriteLine("│  ?? 插件管理:                                                 │");
        Console.WriteLine("│     plugins              查看已加载插件                       │");
        Console.WriteLine("│     add-mcp <名> <命令>  动态添加 MCP 服务                    │");
        Console.WriteLine("│                                                              │");
        Console.WriteLine("│  ?? 测试计划:                                                 │");
        Console.WriteLine("│     save-plan [名称]     保存最近生成的测试计划               │");
        Console.WriteLine("│     list-plans           列出所有测试计划                     │");
        Console.WriteLine("│     run-plan <名称>      执行指定计划                         │");
        Console.WriteLine("│                                                              │");
        Console.WriteLine("│  ??  系统命令:                                                │");
        Console.WriteLine("│     status               查看系统状态                         │");
        Console.WriteLine("│     clear                清空对话历史                         │");
        Console.WriteLine("│     exit                 退出程序                             │");
        Console.WriteLine("│                                                              │");
        Console.WriteLine("│  ??  快捷键:                                                  │");
        Console.WriteLine("│     Ctrl+C               中断当前回复                         │");
        Console.WriteLine("│                                                              │");
        Console.WriteLine("└──────────────────────────────────────────────────────────────┘");
        Console.WriteLine();
    }
}
