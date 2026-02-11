using System.Text.Json;
using AIDs.Shared.Shared.Models;
using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace AIDs.Shared.Testing.Plugins;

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

    [KernelFunction, Description("从 URL 或本地文件加载 API 文档（Swagger/OpenAPI）")]
    public async Task<string> LoadApiDocumentFromUrl(
        [Description("Swagger/OpenAPI 文档 URL 或本地文件路径")] string urlOrPath,
        [Description("API 名称")] string apiName = "API")
    {
        try
        {
            string json;
            
            // 判断是本地文件路径还是 URL
            if (File.Exists(urlOrPath))
            {
                Console.WriteLine($"[调试] 正在从本地文件加载 API 文档: {urlOrPath}");
                json = await File.ReadAllTextAsync(urlOrPath);
                Console.WriteLine($"[调试] 已读取文档，长度: {json.Length} 字符");
            }
            else if (Uri.TryCreate(urlOrPath, UriKind.Absolute, out var uri) && 
                     (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                Console.WriteLine($"[调试] 正在从 URL 加载 API 文档: {urlOrPath}");
                
                var response = await _httpClient.GetAsync(urlOrPath);
                
                if (!response.IsSuccessStatusCode)
                {
                    return $"❌ HTTP 请求失败: {response.StatusCode}";
                }

                json = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"[调试] 已下载文档，长度: {json.Length} 字符");
            }
            else
            {
                return $"❌ 无效的路径或 URL: {urlOrPath}";
            }
            
            if (string.IsNullOrWhiteSpace(json))
            {
                return "❌ 文档内容为空";
            }
            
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
        catch (IOException ex)
        {
            return $"❌ 文件读取失败: {ex.Message}";
        }
        catch (Exception ex)
        {
            return $"❌ 无法加载文档: {ex.GetType().Name} - {ex.Message}\n调用栈: {ex.StackTrace}";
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
        
        // 返回包含 requestBody 示例和参数结构的端点信息
        var simplified = new
        {
            name = _currentDocument.Name,
            baseUrl = _currentDocument.BaseUrl,
            authType = _currentDocument.AuthType,
            endpoints = _currentDocument.Endpoints.Select(e => new
            {
                path = e.Path,
                method = e.Method,
                summary = e.Summary ?? "",
                parameters = e.Parameters?.Select(p => new
                {
                    name = p.Name,
                    @in = p.In,
                    type = p.Type,
                    required = p.Required,
                    description = p.Description ?? ""
                }).ToList(),
                requestBodySchema = e.RequestBodyExample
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

    /// <summary>
    /// 缩进多行文本
    /// </summary>
    private static string IndentLines(string text, string indent)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var lines = text.Split('\n');
        return string.Join('\n', lines.Select(line => indent + line));
    }

    private string? ExtractBaseUrl(JsonDocument doc)
    {
        try
        {
            var root = doc.RootElement;
            if (root.TryGetProperty("baseUrl", out var baseUrl) && baseUrl.ValueKind == JsonValueKind.String)
            {
                return baseUrl.GetString();
            }

            if (root.TryGetProperty("servers", out var servers) && servers.ValueKind == JsonValueKind.Array)
            {
                var firstServer = servers.EnumerateArray().FirstOrDefault();
                if (firstServer.ValueKind == JsonValueKind.Object && firstServer.TryGetProperty("url", out var url))
                {
                    return url.GetString();
                }
            }

            if (root.TryGetProperty("host", out var host) && host.ValueKind == JsonValueKind.String)
            {
                var scheme = "https";
                if (root.TryGetProperty("schemes", out var schemes) && schemes.ValueKind == JsonValueKind.Array)
                {
                    var firstScheme = schemes.EnumerateArray().FirstOrDefault();
                    if (firstScheme.ValueKind == JsonValueKind.String)
                    {
                        scheme = firstScheme.GetString() ?? scheme;
                    }
                }

                var basePath = root.TryGetProperty("basePath", out var bp) && bp.ValueKind == JsonValueKind.String
                    ? bp.GetString()
                    : "";

                return $"{scheme}://{host.GetString()}{basePath}";
            }

            if (root.TryGetProperty("variable", out var variables) && variables.ValueKind == JsonValueKind.Array)
            {
                foreach (var variable in variables.EnumerateArray())
                {
                    if (variable.ValueKind != JsonValueKind.Object) continue;
                    if (!variable.TryGetProperty("key", out var keyEl) || keyEl.ValueKind != JsonValueKind.String) continue;
                    var key = keyEl.GetString();
                    if (!string.Equals(key, "baseUrl", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(key, "base_url", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(key, "host", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (variable.TryGetProperty("value", out var valueEl) && valueEl.ValueKind == JsonValueKind.String)
                    {
                        return valueEl.GetString();
                    }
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
            var root = doc.RootElement;

            if (TryParseOpenApi(root, endpoints))
            {
                return endpoints;
            }

            if (TryParsePostman(root, endpoints))
            {
                return endpoints;
            }

            if (TryParseGenericEndpointArray(root, endpoints))
            {
                return endpoints;
            }

            TryParseYApi(root, endpoints);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[警告] 解析端点时出错: {ex.Message}");
        }

        return endpoints;
    }

    private static bool TryParseOpenApi(JsonElement root, List<ApiEndpoint> endpoints)
    {
        if (!root.TryGetProperty("paths", out var paths) || paths.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var schemas = ExtractSchemas(root);

        foreach (var path in paths.EnumerateObject())
        {
            var pathParameters = ExtractParameters(path.Value, schemas);

            foreach (var method in path.Value.EnumerateObject())
            {
                if (!IsHttpMethod(method.Name)) continue;

                var endpoint = new ApiEndpoint
                {
                    Path = path.Name,
                    Method = method.Name.ToUpperInvariant(),
                    Parameters = MergeParameters(pathParameters, ExtractParameters(method.Value, schemas))
                };

                if (method.Value.TryGetProperty("summary", out var summary))
                {
                    endpoint.Summary = summary.GetString();
                }

                if (method.Value.TryGetProperty("description", out var desc))
                {
                    endpoint.Description = desc.GetString();
                }

                if (TryBuildRequestBodyInfo(method.Value, schemas, out var requestInfo))
                {
                    endpoint.RequestBodyExample = requestInfo;
                }

                endpoints.Add(endpoint);
            }
        }

        return endpoints.Count > 0;
    }

    private static bool TryParseGenericEndpointArray(JsonElement root, List<ApiEndpoint> endpoints)
    {
        if (!TryGetArrayProperty(root, out var array, "endpoints", "apis", "items"))
        {
            return false;
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var path = GetStringProperty(item, "path") ?? GetStringProperty(item, "url") ?? "";
            var method = GetStringProperty(item, "method") ?? GetStringProperty(item, "httpMethod") ?? "GET";
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var endpoint = new ApiEndpoint
            {
                Path = path,
                Method = method.ToUpperInvariant(),
                Summary = GetStringProperty(item, "summary") ?? GetStringProperty(item, "name"),
                Description = GetStringProperty(item, "description")
            };

            endpoint.Parameters = ExtractGenericParameters(item);
            if (TryBuildRequestBodyInfo(item, null, out var requestInfo))
            {
                endpoint.RequestBodyExample = requestInfo;
            }

            endpoints.Add(endpoint);
        }

        return endpoints.Count > 0;
    }

    private static bool TryParseYApi(JsonElement root, List<ApiEndpoint> endpoints)
    {
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!data.TryGetProperty("list", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;

            var path = GetStringProperty(item, "path") ?? "";
            var method = GetStringProperty(item, "method") ?? "GET";
            if (string.IsNullOrWhiteSpace(path)) continue;

            var endpoint = new ApiEndpoint
            {
                Path = path,
                Method = method.ToUpperInvariant(),
                Summary = GetStringProperty(item, "title"),
                Description = GetStringProperty(item, "desc")
            };

            endpoint.Parameters = ExtractYApiParameters(item);
            if (TryBuildYApiRequestBody(item, out var requestInfo))
            {
                endpoint.RequestBodyExample = requestInfo;
            }

            endpoints.Add(endpoint);
        }

        return endpoints.Count > 0;
    }

    private static bool TryParsePostman(JsonElement root, List<ApiEndpoint> endpoints)
    {
        if (!root.TryGetProperty("item", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var item in FlattenPostmanItems(items))
        {
            if (!item.TryGetProperty("request", out var request) || request.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var method = GetStringProperty(request, "method") ?? "GET";
            var url = ExtractPostmanUrl(request);
            if (string.IsNullOrWhiteSpace(url))
            {
                continue;
            }

            var endpoint = new ApiEndpoint
            {
                Path = url,
                Method = method.ToUpperInvariant(),
                Summary = GetStringProperty(item, "name")
            };

            endpoint.Parameters = ExtractPostmanParameters(request);
            if (TryBuildPostmanRequestBody(request, out var requestInfo))
            {
                endpoint.RequestBodyExample = requestInfo;
            }

            endpoints.Add(endpoint);
        }

        return endpoints.Count > 0;
    }

    private static IEnumerable<JsonElement> FlattenPostmanItems(JsonElement items)
    {
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            if (item.TryGetProperty("item", out var children) && children.ValueKind == JsonValueKind.Array)
            {
                foreach (var child in FlattenPostmanItems(children))
                {
                    yield return child;
                }
                continue;
            }
            yield return item;
        }
    }

    private static string ExtractPostmanUrl(JsonElement request)
    {
        if (!request.TryGetProperty("url", out var url))
        {
            return "";
        }

        if (url.ValueKind == JsonValueKind.String)
        {
            return url.GetString() ?? "";
        }

        if (url.ValueKind != JsonValueKind.Object)
        {
            return "";
        }

        if (url.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.String)
        {
            return raw.GetString() ?? "";
        }

        var host = url.TryGetProperty("host", out var hostEl) && hostEl.ValueKind == JsonValueKind.Array
            ? string.Join(".", hostEl.EnumerateArray().Select(h => h.GetString()).Where(h => !string.IsNullOrWhiteSpace(h)))
            : "";
        var path = url.TryGetProperty("path", out var pathEl) && pathEl.ValueKind == JsonValueKind.Array
            ? "/" + string.Join("/", pathEl.EnumerateArray().Select(p => p.GetString()).Where(p => !string.IsNullOrWhiteSpace(p)))
            : "";
        return string.IsNullOrWhiteSpace(host) ? path : $"{host}{path}";
    }

    private static List<ApiParameter>? ExtractPostmanParameters(JsonElement request)
    {
        if (!request.TryGetProperty("url", out var url) || url.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var parameters = new List<ApiParameter>();

        if (url.TryGetProperty("query", out var query) && query.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in query.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var name = GetStringProperty(item, "key") ?? string.Empty;
                if (string.IsNullOrWhiteSpace(name)) continue;

                parameters.Add(new ApiParameter
                {
                    Name = name,
                    In = "query",
                    Type = "string",
                    Required = false,
                    Description = GetStringProperty(item, "description")
                });
            }
        }

        if (url.TryGetProperty("variable", out var vars) && vars.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in vars.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var name = GetStringProperty(item, "key") ?? string.Empty;
                if (string.IsNullOrWhiteSpace(name)) continue;

                parameters.Add(new ApiParameter
                {
                    Name = name,
                    In = "path",
                    Type = "string",
                    Required = false,
                    Description = GetStringProperty(item, "description")
                });
            }
        }

        return parameters.Count > 0 ? parameters : null;
    }

    private static bool TryBuildPostmanRequestBody(JsonElement request, out Dictionary<string, object> requestInfo)
    {
        requestInfo = new Dictionary<string, object>();

        if (!request.TryGetProperty("body", out var body) || body.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var mode = GetStringProperty(body, "mode") ?? "";
        if (string.Equals(mode, "raw", StringComparison.OrdinalIgnoreCase))
        {
            if (body.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.String)
            {
                var rawText = raw.GetString();
                if (!string.IsNullOrWhiteSpace(rawText) && TryParseJson(rawText, out var rawDoc))
                {
                    requestInfo["_contentType"] = "application/json";
                    requestInfo["_example"] = rawDoc.RootElement.Clone();
                    return true;
                }
            }
        }

        if (string.Equals(mode, "urlencoded", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(mode, "formdata", StringComparison.OrdinalIgnoreCase))
        {
            var itemsProp = mode == "urlencoded" ? "urlencoded" : "formdata";
            if (body.TryGetProperty(itemsProp, out var items) && items.ValueKind == JsonValueKind.Array)
            {
                var properties = new Dictionary<string, object>();
                foreach (var item in items.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    var key = GetStringProperty(item, "key") ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(key)) continue;
                    properties[key] = new Dictionary<string, object>
                    {
                        ["type"] = "string"
                    };
                }

                if (properties.Count > 0)
                {
                    requestInfo["_contentType"] = mode == "urlencoded" ? "application/x-www-form-urlencoded" : "multipart/form-data";
                    requestInfo["_schema"] = new Dictionary<string, object>
                    {
                        ["type"] = "object",
                        ["properties"] = properties
                    };
                    requestInfo["_example"] = properties.Keys.ToDictionary(k => k, _ => (object)$"<<{_}>>");
                    return true;
                }
            }
        }

        return false;
    }

    private static List<ApiParameter>? ExtractGenericParameters(JsonElement item)
    {
        var parameters = new List<ApiParameter>();
        if (item.TryGetProperty("parameters", out var parametersEl) && parametersEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var param in parametersEl.EnumerateArray())
            {
                if (param.ValueKind != JsonValueKind.Object) continue;
                var name = GetStringProperty(param, "name") ?? string.Empty;
                if (string.IsNullOrWhiteSpace(name)) continue;

                parameters.Add(new ApiParameter
                {
                    Name = name,
                    In = GetStringProperty(param, "in") ?? GetStringProperty(param, "location") ?? "query",
                    Type = GetStringProperty(param, "type") ?? "string",
                    Required = param.TryGetProperty("required", out var req) && req.ValueKind == JsonValueKind.True,
                    Description = GetStringProperty(param, "description")
                });
            }
        }

        if (item.TryGetProperty("query", out var query) && query.ValueKind == JsonValueKind.Array)
        {
            foreach (var param in query.EnumerateArray())
            {
                if (param.ValueKind != JsonValueKind.Object) continue;
                var name = GetStringProperty(param, "name") ?? GetStringProperty(param, "key") ?? string.Empty;
                if (string.IsNullOrWhiteSpace(name)) continue;

                parameters.Add(new ApiParameter
                {
                    Name = name,
                    In = "query",
                    Type = GetStringProperty(param, "type") ?? "string",
                    Required = param.TryGetProperty("required", out var req) && req.ValueKind == JsonValueKind.True,
                    Description = GetStringProperty(param, "description")
                });
            }
        }

        return parameters.Count > 0 ? parameters : null;
    }

    private static List<ApiParameter>? ExtractYApiParameters(JsonElement item)
    {
        var parameters = new List<ApiParameter>();
        if (item.TryGetProperty("req_query", out var query) && query.ValueKind == JsonValueKind.Array)
        {
            foreach (var param in query.EnumerateArray())
            {
                if (param.ValueKind != JsonValueKind.Object) continue;
                var name = GetStringProperty(param, "name") ?? "";
                if (string.IsNullOrWhiteSpace(name)) continue;

                parameters.Add(new ApiParameter
                {
                    Name = name,
                    In = "query",
                    Type = GetStringProperty(param, "type") ?? "string",
                    Required = param.TryGetProperty("required", out var req) && req.ValueKind == JsonValueKind.True,
                    Description = GetStringProperty(param, "desc") ?? GetStringProperty(param, "description")
                });
            }
        }

        if (item.TryGetProperty("req_params", out var pathParams) && pathParams.ValueKind == JsonValueKind.Array)
        {
            foreach (var param in pathParams.EnumerateArray())
            {
                if (param.ValueKind != JsonValueKind.Object) continue;
                var name = GetStringProperty(param, "name") ?? "";
                if (string.IsNullOrWhiteSpace(name)) continue;

                parameters.Add(new ApiParameter
                {
                    Name = name,
                    In = "path",
                    Type = GetStringProperty(param, "type") ?? "string",
                    Required = param.TryGetProperty("required", out var req) && req.ValueKind == JsonValueKind.True,
                    Description = GetStringProperty(param, "desc") ?? GetStringProperty(param, "description")
                });
            }
        }

        return parameters.Count > 0 ? parameters : null;
    }

    private static bool TryBuildYApiRequestBody(JsonElement item, out Dictionary<string, object> requestInfo)
    {
        requestInfo = new Dictionary<string, object>();

        var bodyType = GetStringProperty(item, "req_body_type") ?? "";
        if (string.Equals(bodyType, "json", StringComparison.OrdinalIgnoreCase))
        {
            var bodySchema = GetStringProperty(item, "req_body_other");
            if (!string.IsNullOrWhiteSpace(bodySchema) && TryParseJson(bodySchema, out var schemaDoc))
            {
                var example = BuildExampleFromSchema(schemaDoc.RootElement, null, 3, 0);
                requestInfo["_contentType"] = "application/json";
                requestInfo["_schema"] = BuildSchemaShape(schemaDoc.RootElement, null, 3, 0);
                requestInfo["_example"] = example ?? new Dictionary<string, object>();
                return true;
            }
        }

        if (item.TryGetProperty("req_body_form", out var form) && form.ValueKind == JsonValueKind.Array)
        {
            var properties = new Dictionary<string, object>();
            var example = new Dictionary<string, object>();
            foreach (var field in form.EnumerateArray())
            {
                if (field.ValueKind != JsonValueKind.Object) continue;
                var name = GetStringProperty(field, "name") ?? "";
                if (string.IsNullOrWhiteSpace(name)) continue;
                properties[name] = new Dictionary<string, object>
                {
                    ["type"] = GetStringProperty(field, "type") ?? "string"
                };
                example[name] = $"<<{name}>>";
            }

            if (properties.Count > 0)
            {
                requestInfo["_contentType"] = "application/x-www-form-urlencoded";
                requestInfo["_schema"] = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["properties"] = properties
                };
                requestInfo["_example"] = example;
                return true;
            }
        }

        return false;
    }

    private static Dictionary<string, JsonElement> ExtractSchemas(JsonElement root)
    {
        var schemas = new Dictionary<string, JsonElement>();

        if (root.TryGetProperty("components", out var components) && components.TryGetProperty("schemas", out var schemasElement))
        {
            foreach (var schemaProp in schemasElement.EnumerateObject())
            {
                schemas[schemaProp.Name] = schemaProp.Value;
            }
        }

        if (root.TryGetProperty("definitions", out var definitions) && definitions.ValueKind == JsonValueKind.Object)
        {
            foreach (var schemaProp in definitions.EnumerateObject())
            {
                schemas[schemaProp.Name] = schemaProp.Value;
            }
        }

        return schemas;
    }

    private static bool TryBuildRequestBodyInfo(JsonElement operation, Dictionary<string, JsonElement>? schemas, out Dictionary<string, object> requestInfo)
    {
        requestInfo = new Dictionary<string, object>();

        if (operation.TryGetProperty("requestBody", out var requestBody) && requestBody.ValueKind == JsonValueKind.Object)
        {
            if (requestBody.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Object)
            {
                var contentType = SelectContentType(content, out var schema);
                if (schema.HasValue)
                {
                    var example = BuildExampleFromSchema(schema.Value, schemas, 4, 0);
                    requestInfo["_contentType"] = contentType;
                    requestInfo["_schema"] = BuildSchemaShape(schema.Value, schemas, 4, 0);
                    if (example != null)
                    {
                        requestInfo["_example"] = example;
                    }
                    return requestInfo.Count > 0;
                }
            }
        }

        if (operation.TryGetProperty("parameters", out var parameters) && parameters.ValueKind == JsonValueKind.Array)
        {
            foreach (var param in parameters.EnumerateArray())
            {
                if (param.ValueKind != JsonValueKind.Object) continue;
                var location = GetStringProperty(param, "in") ?? "";
                if (!string.Equals(location, "body", StringComparison.OrdinalIgnoreCase)) continue;

                if (param.TryGetProperty("schema", out var schema))
                {
                    var example = BuildExampleFromSchema(schema, schemas, 4, 0);
                    requestInfo["_contentType"] = "application/json";
                    requestInfo["_schema"] = BuildSchemaShape(schema, schemas, 4, 0);
                    if (example != null)
                    {
                        requestInfo["_example"] = example;
                    }
                    return requestInfo.Count > 0;
                }
            }
        }

        return false;
    }

    private static string SelectContentType(JsonElement content, out JsonElement? schema)
    {
        schema = null;
        var preferred = new[] { "application/json", "application/*+json", "text/json", "multipart/form-data", "application/x-www-form-urlencoded" };

        foreach (var contentType in preferred)
        {
            if (content.TryGetProperty(contentType, out var contentObj) && contentObj.ValueKind == JsonValueKind.Object)
            {
                if (contentObj.TryGetProperty("schema", out var schemaEl))
                {
                    schema = schemaEl;
                    return contentType;
                }
            }
        }

        foreach (var entry in content.EnumerateObject())
        {
            if (entry.Value.ValueKind == JsonValueKind.Object && entry.Value.TryGetProperty("schema", out var schemaEl))
            {
                schema = schemaEl;
                return entry.Name;
            }
        }

        return "application/json";
    }

    private static List<ApiParameter>? ExtractParameters(JsonElement operation, Dictionary<string, JsonElement>? schemas)
    {
        if (!operation.TryGetProperty("parameters", out var parameters) || parameters.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var result = new List<ApiParameter>();
        foreach (var param in parameters.EnumerateArray())
        {
            if (param.ValueKind != JsonValueKind.Object) continue;
            var name = GetStringProperty(param, "name") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name)) continue;

            var location = GetStringProperty(param, "in") ?? "query";
            if (string.Equals(location, "body", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var type = GetStringProperty(param, "type");
            if (string.IsNullOrWhiteSpace(type) && param.TryGetProperty("schema", out var schema))
            {
                type = GetSchemaType(schema, schemas) ?? "object";
            }

            result.Add(new ApiParameter
            {
                Name = name,
                In = location,
                Type = string.IsNullOrWhiteSpace(type) ? "string" : type,
                Required = param.TryGetProperty("required", out var req) && req.ValueKind == JsonValueKind.True,
                Description = GetStringProperty(param, "description")
            });
        }

        return result.Count > 0 ? result : null;
    }

    private static List<ApiParameter>? MergeParameters(List<ApiParameter>? pathParams, List<ApiParameter>? methodParams)
    {
        if (pathParams == null && methodParams == null) return null;
        if (pathParams == null) return methodParams;
        if (methodParams == null) return pathParams;

        var merged = new List<ApiParameter>(pathParams);
        foreach (var param in methodParams)
        {
            if (merged.All(p => !string.Equals(p.Name, param.Name, StringComparison.OrdinalIgnoreCase) || !string.Equals(p.In, param.In, StringComparison.OrdinalIgnoreCase)))
            {
                merged.Add(param);
            }
        }

        return merged;
    }

    private static string? GetSchemaType(JsonElement schema, Dictionary<string, JsonElement>? schemas)
    {
        var resolved = ResolveSchema(schema, schemas);
        if (resolved.ValueKind == JsonValueKind.Object && resolved.TryGetProperty("type", out var typeEl) && typeEl.ValueKind == JsonValueKind.String)
        {
            return typeEl.GetString();
        }

        return null;
    }

    private static JsonElement ResolveSchema(JsonElement schema, Dictionary<string, JsonElement>? schemas)
    {
        if (schema.ValueKind == JsonValueKind.Object && schema.TryGetProperty("$ref", out var refValue))
        {
            var refPath = refValue.GetString();
            if (!string.IsNullOrWhiteSpace(refPath))
            {
                var schemaName = refPath.Split('/').LastOrDefault();
                if (!string.IsNullOrWhiteSpace(schemaName) && schemas != null && schemas.TryGetValue(schemaName, out var resolvedSchema))
                {
                    return resolvedSchema;
                }
            }
        }

        return schema;
    }

    private static object? BuildExampleFromSchema(
        JsonElement schema,
        Dictionary<string, JsonElement>? schemas,
        int maxDepth,
        int currentDepth)
    {
        if (currentDepth >= maxDepth)
        {
            return null;
        }

        var resolved = ResolveSchema(schema, schemas);

        if (resolved.ValueKind == JsonValueKind.Object)
        {
            if (resolved.TryGetProperty("type", out var typeElement) && typeElement.ValueKind == JsonValueKind.String)
            {
                var type = typeElement.GetString();
                return type switch
                {
                    "object" => BuildObjectExample(resolved, schemas, maxDepth, currentDepth),
                    "array" => BuildArrayExample(resolved, schemas, maxDepth, currentDepth),
                    "integer" or "number" => 0,
                    "boolean" => false,
                    "string" => "<<value>>",
                    _ => "<<value>>"
                };
            }

            if (resolved.TryGetProperty("properties", out _))
            {
                return BuildObjectExample(resolved, schemas, maxDepth, currentDepth);
            }
        }

        return null;
    }

    private static object? BuildObjectExample(JsonElement schema, Dictionary<string, JsonElement>? schemas, int maxDepth, int currentDepth)
    {
        if (!schema.TryGetProperty("properties", out var properties) || properties.ValueKind != JsonValueKind.Object)
        {
            return new Dictionary<string, object>();
        }

        var result = new Dictionary<string, object>();
        foreach (var prop in properties.EnumerateObject())
        {
            var propExample = BuildExampleFromSchema(prop.Value, schemas, maxDepth, currentDepth + 1);
            result[prop.Name] = propExample ?? $"<<{prop.Name}>>";
        }

        return result;
    }

    private static object BuildArrayExample(JsonElement schema, Dictionary<string, JsonElement>? schemas, int maxDepth, int currentDepth)
    {
        if (schema.TryGetProperty("items", out var items))
        {
            var itemExample = BuildExampleFromSchema(items, schemas, maxDepth, currentDepth + 1);
            if (itemExample != null)
            {
                return new[] { itemExample };
            }
        }

        return Array.Empty<object>();
    }

    private static object BuildSchemaShape(
        JsonElement schema,
        Dictionary<string, JsonElement>? schemas,
        int maxDepth,
        int currentDepth)
    {
        if (currentDepth >= maxDepth)
        {
            return new Dictionary<string, object> { ["type"] = "object" };
        }

        var resolved = ResolveSchema(schema, schemas);
        if (resolved.ValueKind == JsonValueKind.Object)
        {
            if (resolved.TryGetProperty("type", out var typeElement) && typeElement.ValueKind == JsonValueKind.String)
            {
                var type = typeElement.GetString() ?? "object";
                if (type == "object")
                {
                    var properties = new Dictionary<string, object>();
                    if (resolved.TryGetProperty("properties", out var props) && props.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var prop in props.EnumerateObject())
                        {
                            properties[prop.Name] = BuildSchemaShape(prop.Value, schemas, maxDepth, currentDepth + 1);
                        }
                    }

                    var shape = new Dictionary<string, object>
                    {
                        ["type"] = "object",
                        ["properties"] = properties
                    };

                    if (resolved.TryGetProperty("required", out var required) && required.ValueKind == JsonValueKind.Array)
                    {
                        shape["required"] = required.EnumerateArray()
                            .Where(r => r.ValueKind == JsonValueKind.String)
                            .Select(r => r.GetString())
                            .Where(r => !string.IsNullOrWhiteSpace(r))
                            .ToArray();
                    }

                    return shape;
                }

                if (type == "array")
                {
                    return new Dictionary<string, object>
                    {
                        ["type"] = "array",
                        ["items"] = resolved.TryGetProperty("items", out var items)
                            ? BuildSchemaShape(items, schemas, maxDepth, currentDepth + 1)
                            : new Dictionary<string, object> { ["type"] = "object" }
                    };
                }

                return new Dictionary<string, object> { ["type"] = type };
            }

            if (resolved.TryGetProperty("properties", out _))
            {
                return BuildSchemaShape(resolved, schemas, maxDepth, currentDepth + 1);
            }
        }

        return new Dictionary<string, object> { ["type"] = "object" };
    }

    private static bool TryGetArrayProperty(JsonElement root, out JsonElement array, params string[] names)
    {
        foreach (var name in names)
        {
            if (root.TryGetProperty(name, out array) && array.ValueKind == JsonValueKind.Array)
            {
                return true;
            }
        }

        array = default;
        return false;
    }

    private static string? GetStringProperty(JsonElement obj, string name)
    {
        if (obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }

        return null;
    }

    private static bool TryParseJson(string raw, out JsonDocument doc)
    {
        try
        {
            doc = JsonDocument.Parse(raw);
            return true;
        }
        catch
        {
            doc = null!;
            return false;
        }
    }

    private static bool IsHttpMethod(string method)
        => method is "get" or "post" or "put" or "delete" or "patch" or "options" or "head";
}
