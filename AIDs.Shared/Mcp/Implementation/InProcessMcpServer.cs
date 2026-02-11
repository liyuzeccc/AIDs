using AIDs.Shared.Shared.Mcp;
using AIDs.Shared.Shared.Mcp.Protocol;
using System.Collections.Concurrent;
using System.Text.Json;

namespace AIDs.Shared.Shared.Mcp.Implementation;

public sealed class InProcessMcpServer
{
    private readonly ConcurrentDictionary<string, Func<JsonElement, Task<object>>> _tools = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, McpTool> _toolSpecs = new(StringComparer.OrdinalIgnoreCase);

    public InProcessMcpServer AddTool(string name, string description, JsonElement inputSchema, Func<JsonElement, Task<object>> handler)
    {
        _tools[name] = handler;
        _toolSpecs[name] = new McpTool
        {
            Name = name,
            Description = description,
            InputSchema = inputSchema
        };
        return this;
    }

    public Task<JsonRpcResponse> HandleAsync(JsonRpcRequest request)
    {
        return request.Method switch
        {
            "tools/list" => Task.FromResult(new JsonRpcResponse
            {
                Id = request.Id,
                Result = new
                {
                    tools = _toolSpecs.Values.OrderBy(t => t.Name).ToArray()
                }
            }),
            "tools/call" => HandleToolCallAsync(request),
            _ => Task.FromResult(new JsonRpcResponse
            {
                Id = request.Id,
                Error = new JsonRpcError { Code = -32601, Message = $"Method not found: {request.Method}" }
            })
        };
    }

    private async Task<JsonRpcResponse> HandleToolCallAsync(JsonRpcRequest request)
    {
        if (request.Params is null)
        {
            return new JsonRpcResponse
            {
                Id = request.Id,
                Error = new JsonRpcError { Code = -32602, Message = "Missing params" }
            };
        }

        var p = request.Params.Value;
        if (!p.TryGetProperty("name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String)
        {
            return new JsonRpcResponse
            {
                Id = request.Id,
                Error = new JsonRpcError { Code = -32602, Message = "Missing tool name" }
            };
        }

        var name = nameElement.GetString()!;
        if (!_tools.TryGetValue(name, out var handler))
        {
            return new JsonRpcResponse
            {
                Id = request.Id,
                Error = new JsonRpcError { Code = -32602, Message = $"Unknown tool: {name}" }
            };
        }

        var args = p.TryGetProperty("arguments", out var argsElement) ? argsElement : default;
        var safeArgs = args.ValueKind == JsonValueKind.Undefined ? JsonDocument.Parse("{}").RootElement : args;

        try
        {
            var result = await handler(safeArgs);
            return new JsonRpcResponse { Id = request.Id, Result = result };
        }
        catch (Exception ex)
        {
            return new JsonRpcResponse
            {
                Id = request.Id,
                Error = new JsonRpcError { Code = -32000, Message = "Tool execution failed", Data = ex.Message }
            };
        }
    }
}
