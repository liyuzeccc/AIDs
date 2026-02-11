using AIDs.Shared.Shared.Mcp;
using Microsoft.SemanticKernel;
using System.ComponentModel;
using System.Text.Json;

namespace AIDs.Shared.Plugins;

public sealed class McpPlugin
{
    private readonly IMcpClient _client;

    public McpPlugin(IMcpClient client)
    {
        _client = client;
    }

    [KernelFunction, Description("List tools provided by the embedded MCP server")]
    public async Task<string> ListTools()
    {
        var tools = await _client.ListToolsAsync();
        return JsonSerializer.Serialize(tools, new JsonSerializerOptions { WriteIndented = true });
    }

    [KernelFunction, Description("Call a tool on the embedded MCP server")]
    public async Task<string> CallTool(
        [Description("Tool name")]
        string name,
        [Description("Tool arguments as a JSON object string")]
        string argumentsJson)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        var result = await _client.CallToolAsync(name, doc.RootElement);
        return result.ValueKind == JsonValueKind.String ? result.GetString() ?? string.Empty : result.GetRawText();
    }
}
