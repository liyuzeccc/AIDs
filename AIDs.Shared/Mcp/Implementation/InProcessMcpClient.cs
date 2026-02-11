using AIDs.Shared.Shared.Mcp;
using AIDs.Shared.Shared.Mcp.Protocol;
using System.Text.Json;

namespace AIDs.Shared.Shared.Mcp.Implementation;

public sealed class InProcessMcpClient : IMcpClient
{
    private readonly InProcessMcpServer _server;

    public InProcessMcpClient(InProcessMcpServer server)
    {
        _server = server;
    }

    public async Task<IReadOnlyList<McpTool>> ListToolsAsync(CancellationToken cancellationToken = default)
    {
        var req = new JsonRpcRequest { Id = Guid.NewGuid().ToString("n"), Method = "tools/list" };
        var resp = await _server.HandleAsync(req);
        if (resp.Error is not null)
        {
            throw new InvalidOperationException(resp.Error.Message);
        }

        var json = JsonSerializer.SerializeToElement(resp.Result!);
        if (!json.TryGetProperty("tools", out var toolsElement) || toolsElement.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<McpTool>();
        }

        var tools = JsonSerializer.Deserialize<McpTool[]>(toolsElement.GetRawText());
        return tools ?? Array.Empty<McpTool>();
    }

    public async Task<JsonElement> CallToolAsync(string name, JsonElement arguments, CancellationToken cancellationToken = default)
    {
        var p = JsonSerializer.SerializeToElement(new { name, arguments });
        var req = new JsonRpcRequest { Id = Guid.NewGuid().ToString("n"), Method = "tools/call", Params = p };
        var resp = await _server.HandleAsync(req);
        if (resp.Error is not null)
        {
            throw new InvalidOperationException(resp.Error.Message);
        }

        return JsonSerializer.SerializeToElement(resp.Result!);
    }
}
