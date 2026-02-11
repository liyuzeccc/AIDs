using System.Text.Json;
using AIDs.Shared.Shared.Models;

namespace AIDs.Shared.Testing.Services;

/// <summary>
/// 澄清对话管理器 - 负责生成澄清问题并收集用户回答
/// </summary>
public sealed class ClarificationManager
{
    /// <summary>
    /// 解析 AI 生成的澄清问题 JSON
    /// </summary>
    public List<string> ParseQuestions(string questionsJson)
    {
        try
        {
            var doc = JsonDocument.Parse(questionsJson);
            if (doc.RootElement.TryGetProperty("questions", out var questions))
            {
                return questions.EnumerateArray()
                    .Select(q => q.GetString() ?? "")
                    .Where(q => !string.IsNullOrEmpty(q))
                    .ToList();
            }
        }
        catch
        {
            // 如果解析失败，返回空列表
        }

        return new List<string>();
    }

    /// <summary>
    /// 在控制台显示问题并收集用户回答
    /// </summary>
    public async Task<Dictionary<string, string>> CollectAnswersAsync(List<string> questions)
    {
        var answers = new Dictionary<string, string>();

        if (questions.Count == 0)
        {
            Console.WriteLine("? 需求信息已完整，无需澄清。\n");
            return answers;
        }

        Console.WriteLine("\n━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
        Console.WriteLine("?? 需要澄清以下信息：");
        Console.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n");

        for (int i = 0; i < questions.Count; i++)
        {
            Console.WriteLine($"? {questions[i]}");
            Console.Write($"   回答 {i + 1}: ");

            var answer = Console.ReadLine()?.Trim();
            if (!string.IsNullOrEmpty(answer))
            {
                answers[$"question_{i + 1}"] = answer;
                answers[questions[i]] = answer;
            }

            Console.WriteLine();
        }

        Console.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n");
        return answers;
    }

    /// <summary>
    /// 将回答转换为 JSON 字符串（供 AI 使用）
    /// </summary>
    public string AnswersToJson(Dictionary<string, string> answers)
    {
        return JsonSerializer.Serialize(answers, new JsonSerializerOptions { WriteIndented = true });
    }
}
