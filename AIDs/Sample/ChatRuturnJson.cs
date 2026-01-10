//using Microsoft.SemanticKernel;
//using Microsoft.SemanticKernel.Connectors.OpenAI;
//using System.Text.Json;

//namespace AIDs.Sample
//{
//    public class ChatRuturnJson
//    {
//        public static async Task Run()
//        {
//            // 1. 创建Kernel (修正端点)
//            var builder = Kernel.CreateBuilder();

//            // 关键修正：使用正确的端点，并移除可能导致问题的 ToolCallBehavior
//            builder
//                //.AddOpenAIChatCompletion("qwen3-vl:4b", "http://localhost:11434", "ollama")
//                .AddOpenAIChatCompletion(
//                modelId: "qwen3-vl:4b",     // 确认模型名，也可能是 "deepseek-reasoner"
//        apiKey: Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY") ?? "sk-REPLACE_ME",  // 建议使用环境变量
//        endpoint: new Uri("http://localhost:11434/v1") // 修正：移除 "/v1"
//    )

//builder.AddOpenAIChatCompletion(
//    modelId: "qwen3:8b",
//    apiKey: Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY") ?? "sk-189a02ef178f46088960bbd32172fa7e",
//    endpoint: new Uri("http://localhost:11434/v1")
//);
//                ;
//            var kernel = builder.Build();
//            // 2. 定义优化的提示词函数 (引导模型返回JSON)
//            var functionDefinition = kernel.CreateFunctionFromPrompt(
//                promptTemplate: """
//    请严格按以下JSON格式分析文本，不要返回任何其他解释。
//    {
//      "summary": "文本的摘要",
//      "keyPoints": ["要点1", "要点2"],
//      "sentimentScore": 0,
//      "metadata": {
//        "language": "检测到的语言",
//        "estimatedLength": "字符数"
//      }
//    }
//    需要分析的文本是：{{$input}}
//    """,
//                new OpenAIPromptExecutionSettings
//                {
//                    Temperature = 0.1, // 降低随机性，使输出更稳定
//                    MaxTokens = 1000   // 根据预期输出长度调整
//                }
//            );

//            // 3. 调用函数
//            var inputText = "Microsoft Semantic Kernel是一个强大的SDK，用于将大型语言模型集成到应用中。它支持插件、规划器和记忆等功能。";
//            Console.WriteLine($"分析文本: {inputText}\n");

//            try
//            {
//                //  var rawResponse = "\n{\n  \"summary\": \"Microsoft Semantic Kernel 是一个用于集成大型语言模型到应用中的强大 SDK，支持插件、规划器和记忆等功能。\",\n  \"keyPoints\": [\"Microsoft Semantic Kernel 是一个强大的 SDK\", \"用于将大型语言模型集成到应用中\", \"支持插件、规划器和记忆等功能\"],\n  \"sentimentScore\": 0.2,\n  \"metadata\": {\n    \"language\": \"zh\",\n    \"estimatedLength\": \"70\"\n  }\n}\n";
//                var result = await kernel.InvokeAsync(functionDefinition, new()
//                {
//                    ["input"] = inputText
//                });

//                //// 4. 处理和解析响应
//                var rawResponse = result.ToString();
//                Console.WriteLine("模型原始响应:");
//                Console.WriteLine(rawResponse);
//                Console.WriteLine("\n" + new string('-', 50) + "\n");

//                // 尝试从响应中提取JSON部分（模型可能在JSON代码块外添加了说明）
//                //var jsonStart = rawResponse.IndexOf("{");
//                //var jsonEnd = rawResponse.LastIndexOf("}") + 1;
//                //var jsonContent = (jsonStart >= 0 && jsonEnd > jsonStart)
//                //    ? rawResponse.Substring(jsonStart, jsonEnd - jsonStart)
//                //    : rawResponse; // 如果没有代码块标记，则使用全部响应

//                // 5. 反序列化
//                var response = JsonSerializer.Deserialize<AnalysisResponse>(rawResponse, new JsonSerializerOptions
//                {
//                    PropertyNameCaseInsensitive = true // 使反序列化不严格区分大小写
//                });

//                if (response != null)
//                {
//                    Console.WriteLine("✅ 解析成功！");
//                    Console.WriteLine($"摘要: {response.Summary}");
//                    Console.WriteLine($"关键要点:");
//                    foreach (var point in response.KeyPoints)
//                    {
//                        Console.WriteLine($"  - {point}");
//                    }
//                    Console.WriteLine($"情感分数: {response.SentimentScore}");
//                    Console.WriteLine("元数据:");
//                    foreach (var kvp in response.Metadata)
//                    {
//                        Console.WriteLine($"  {kvp.Key}: {kvp.Value}");
//                    }
//                }
//            }
//            catch (JsonException jsonEx)
//            {
//                Console.WriteLine($"❌ JSON解析失败: {jsonEx.Message}");
//            }
//            catch (Exception ex)
//            {
//                Console.WriteLine($"❌ 其他错误: {ex.Message}");
//            }

//        }
//    }
//}
