using System.Text.Json;
using AIDs.Testing.Models;
using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace AIDs.Testing.Plugins;

/// <summary>
/// API 文档管理插件 - 负责加载和解析 API 文档
/// </summary>
public sealed class ApiDocumentPlugin
{
    private ApiDocument? _currentDocument;
    private readonly HttpClient _httpClient;

    public ApiDocumentPlugin()
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
        };
        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    [KernelFunction, Description("用户提供 API 文档（OpenAPI/Swagger JSON 格式）")]
    public string LoadApiDocumentFromText(
        [Description("API 文档 JSON 内容")] string documentJson,
        [Description("API 名称")] string apiName = "API",
        [Description("基础 URL")] string? baseUrl = null)
    {
        try
        {
            var doc = JsonDocument.Parse(documentJson);
            _currentDocument = new ApiDocument
            {
                Name = apiName,
                BaseUrl = baseUrl ?? ExtractBaseUrl(doc) ?? "",
                RawContent = documentJson,
                Endpoints = ParseEndpoints(doc)
            };

            return $"✅ 已加载 API 文档：{_currentDocument.Name}\n" +
                   $"   基础 URL: {_currentDocument.BaseUrl}\n" +
                   $"   检测到 {_currentDocument.Endpoints.Count} 个端点";
        }
        catch (Exception ex)
        {
            return $"❌ 文档解析失败: {ex.Message}";
        }
    }

    [KernelFunction, Description("从 URL 加载 API 文档（Swagger/OpenAPI）")]
    public async Task<string> LoadApiDocumentFromUrl(
        [Description("Swagger/OpenAPI 文档 URL")] string url,
        [Description("API 名称")] string apiName = "API")
    {
        try
        {
            Console.WriteLine($"[调试] 正在从 {url} 加载 API 文档...");
            
            var response = await _httpClient.GetAsync(url);
            
            if (!response.IsSuccessStatusCode)
            {
                return $"❌ HTTP 请求失败: {response.StatusCode}";
            }

            var json = await response.Content.ReadAsStringAsync();
            
            if (string.IsNullOrWhiteSpace(json))
            {
                return "❌ 文档内容为空";
            }

            Console.WriteLine($"[调试] 已下载文档，长度: {json.Length} 字符");
            
            return LoadApiDocumentFromText(json, apiName);
        }
        catch (HttpRequestException ex)
        {
            return $"❌ 网络请求失败: {ex.Message}";
        }
        catch (TaskCanceledException)
        {
            return "❌ 请求超时（30秒）";
        }
        catch (JsonException ex)
        {
            return $"❌ JSON 解析失败: {ex.Message}";
        }
        catch (Exception ex)
        {
            return $"❌ 无法从 URL 加载文档: {ex.GetType().Name} - {ex.Message}\n调用栈: {ex.StackTrace}";
        }
    }

    [KernelFunction, Description("获取当前加载的 API 端点列表")]
    public string GetApiEndpoints()
    {
        if (_currentDocument == null)
        {
            return "⚠️ 尚未加载 API 文档。请先提供文档。";
        }

        var endpoints = _currentDocument.Endpoints
            .Select(e => $"  • {e.Method.ToUpper()} {e.Path} - {e.Summary}")
            .ToList();

        return $"📋 {_currentDocument.Name} 的端点列表：\n" + string.Join("\n", endpoints);
    }

    [KernelFunction, Description("获取完整的 API 文档对象（供其他插件使用）")]
    public string GetCurrentDocument()
    {
        if (_currentDocument == null)
        {
            return "{}";
        }
        
        // 优化：只返回必要字段，不返回 RawContent
        var simplified = new
        {
            name = _currentDocument.Name,
            baseUrl = _currentDocument.BaseUrl,
            authType = _currentDocument.AuthType,
            endpoints = _currentDocument.Endpoints.Select(e => new
            {
                path = e.Path,
                method = e.Method,
                summary = e.Summary ?? ""
            }).ToList()
        };
        
        return JsonSerializer.Serialize(simplified, new JsonSerializerOptions { WriteIndented = false });
    }

    [KernelFunction, Description("获取 API 端点摘要（仅路径和方法）")]
    public string GetEndpointsSummary()
    {
        if (_currentDocument == null)
        {
            return "⚠️ 尚未加载 API 文档";
        }

        var summary = _currentDocument.Endpoints
            .Take(20)
            .Select(e => $"{e.Method} {e.Path}")
            .ToList();

        return string.Join("\n", summary);
    }

    public ApiDocument? CurrentDocument => _currentDocument;

    private string? ExtractBaseUrl(JsonDocument doc)
    {
        try
        {
            if (doc.RootElement.TryGetProperty("servers", out var servers) && servers.ValueKind == JsonValueKind.Array)
            {
                var firstServer = servers.EnumerateArray().FirstOrDefault();
                if (firstServer.TryGetProperty("url", out var url))
                {
                    return url.GetString();
                }
            }
        }
        catch
        {
            // 忽略解析错误
        }
        return null;
    }

    private List<ApiEndpoint> ParseEndpoints(JsonDocument doc)
    {
        var endpoints = new List<ApiEndpoint>();

        try
        {
            if (!doc.RootElement.TryGetProperty("paths", out var paths))
            {
                return endpoints;
            }

            foreach (var path in paths.EnumerateObject())
            {
                foreach (var method in path.Value.EnumerateObject())
                {
                    if (method.Name == "parameters") continue;

                    var endpoint = new ApiEndpoint
                    {
                        Path = path.Name,
                        Method = method.Name.ToUpperInvariant()
                    };

                    if (method.Value.TryGetProperty("summary", out var summary))
                    {
                        endpoint.Summary = summary.GetString();
                    }

                    if (method.Value.TryGetProperty("description", out var desc))
                    {
                        endpoint.Description = desc.GetString();
                    }

                    endpoints.Add(endpoint);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[警告] 解析端点时出错: {ex.Message}");
        }

        return endpoints;
    }
}
