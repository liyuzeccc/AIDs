using System.Text.Json;
using AIDs.Shared.Shared.Models;

namespace AIDs.Shared.Testing.Services;

/// <summary>
/// 用户确认管理器 - 负责展示测试计划并等待用户确认
/// </summary>
public sealed class ConfirmationManager
{
    /// <summary>
    /// 格式化显示测试计划供用户审核
    /// </summary>
    public void DisplayTestPlanForReview(TestPlan plan)
    {
        Console.WriteLine("\n━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
        Console.WriteLine($"?? 测试计划：{plan.Name}");
        Console.WriteLine($"描述：{plan.Description}");
        Console.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n");

        foreach (var step in plan.Steps)
        {
            Console.WriteLine($"?? 步骤 {step.StepNumber}: {step.Description}");
            Console.WriteLine($"   {step.Method} {step.Url}");

            if (step.Headers?.Count > 0)
            {
                Console.WriteLine($"   Headers:");
                foreach (var h in step.Headers)
                {
                    Console.WriteLine($"     {h.Key}: {h.Value}");
                }
            }

            // 显示请求体（支持 JsonElement 或字符串）
            string? bodyText = null;
            if (step.RequestBody.HasValue)
            {
                var rb = step.RequestBody.Value;
                if (rb.ValueKind == JsonValueKind.String)
                {
                    bodyText = rb.GetString();
                }
                else if (rb.ValueKind != JsonValueKind.Undefined && rb.ValueKind != JsonValueKind.Null)
                {
                    bodyText = rb.GetRawText();
                }
            }
            else if (step.Request?.Body is not null)
            {
                bodyText = JsonSerializer.Serialize(step.Request.Body);
            }

            if (!string.IsNullOrWhiteSpace(bodyText))
            {
                Console.WriteLine($"   Body: {bodyText}");
            }

            if (step.Assertion != null)
            {
                Console.WriteLine($"   预期: 状态码 {step.Assertion.ExpectedStatusCode}");
                if (!string.IsNullOrEmpty(step.Assertion.ExpectedResponseContains))
                {
                    Console.WriteLine($"   预期响应包含: {step.Assertion.ExpectedResponseContains}");
                }
            }

            Console.WriteLine();
        }

        Console.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
        Console.WriteLine($"状态: ?? 草稿 (Draft) - 等待确认");
        Console.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n");
    }

    /// <summary>
    /// 等待用户确认操作
    /// </summary>
    /// <returns>更新后的测试计划状态</returns>
    public async Task<TestPlanStatus> WaitForUserConfirmationAsync()
    {
        Console.WriteLine("请选择操作：");
        Console.WriteLine("[1] ? 确认执行");
        Console.WriteLine("[2] ??  修改计划");
        Console.WriteLine("[3] ? 取消执行");
        Console.Write("\n输入选项 (1/2/3): ");

        var input = Console.ReadLine()?.Trim();

        return input switch
        {
            "1" or "确认" or "执行" => TestPlanStatus.Confirmed,
            "2" or "修改" => TestPlanStatus.Draft,
            "3" or "取消" => TestPlanStatus.Cancelled,
            _ => await WaitForUserConfirmationAsync()
        };
    }

    /// <summary>
    /// 将测试计划从 JSON 字符串反序列化并展示
    /// </summary>
    public TestPlan? DisplayAndConfirm(string testPlanJson, out TestPlanStatus confirmedStatus)
    {
        try
        {
            var plan = JsonSerializer.Deserialize<TestPlan>(testPlanJson);
            if (plan == null)
            {
                Console.WriteLine("? 无效的测试计划");
                confirmedStatus = TestPlanStatus.Cancelled;
                return null;
            }

            DisplayTestPlanForReview(plan);
            confirmedStatus = WaitForUserConfirmationAsync().Result;
            plan.Status = confirmedStatus;

            return plan;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"? 解析测试计划失败: {ex.Message}");
            confirmedStatus = TestPlanStatus.Cancelled;
            return null;
        }
    }
}
