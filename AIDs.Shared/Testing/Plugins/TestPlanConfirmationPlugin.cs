using System.Text.Json;
using AIDs.Shared.Shared.Models;
using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace AIDs.Shared.Testing.Plugins;

/// <summary>
/// 测试计划确认插件 - 处理用户确认逻辑
/// </summary>
public sealed class TestPlanConfirmationPlugin
{
    [KernelFunction, Description("将测试计划标记为已确认状态（仅在用户明确输入1或确认后调用）")]
    public string ConfirmTestPlan(
        [Description("测试计划 JSON")] string testPlanJson)
    {
        try
        {
            var plan = JsonSerializer.Deserialize<TestPlan>(testPlanJson);
            
            if (plan == null)
            {
                return "{\"error\":\"无效的测试计划\"}";
            }

            // 修改状态为已确认
            plan.Status = TestPlanStatus.Confirmed;
            
            var confirmedPlanJson = JsonSerializer.Serialize(plan, new JsonSerializerOptions { WriteIndented = true });
            
            Console.WriteLine($"[调试] 测试计划已标记为 Confirmed");
            
            return confirmedPlanJson;
        }
        catch (Exception ex)
        {
            return $"{{\"error\":\"确认失败: {ex.Message}\"}}";
        }
    }

    [KernelFunction, Description("显示测试计划并提示用户确认")]
    public string DisplayTestPlanForConfirmation(
        [Description("测试计划 JSON")] string testPlanJson)
    {
        try
        {
            var plan = JsonSerializer.Deserialize<TestPlan>(testPlanJson);
            
            if (plan == null)
            {
                return "? 无效的测试计划";
            }

            // 精简显示模式
            var display = $@"
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
?? {plan.Name}
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

";

            foreach (var step in plan.Steps)
            {
                display += $"?? 步骤{step.StepNumber}: {step.Description}\n   {step.Method} {step.Url}\n";
                
                // 只显示关键信息
                if (step.Assertion?.ExpectedStatusCode != null)
                {
                    display += $"   预期: {step.Assertion.ExpectedStatusCode}\n";
                }
            }

            display += $@"
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
请选择: [1]确认 [2]修改 [3]取消
";

            return display;
        }
        catch (Exception ex)
        {
            return $"? 显示失败: {ex.Message}";
        }
    }
}
