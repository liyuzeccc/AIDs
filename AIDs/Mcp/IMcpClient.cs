using AIDs.Mcp.Protocol;
using System.Text.Json;

namespace AIDs.Mcp;

public interface IMcpClient
{
    Task<IReadOnlyList<McpTool>> ListToolsAsync(CancellationToken cancellationToken = default);
    Task<JsonElement> CallToolAsync(string name, JsonElement arguments, CancellationToken cancellationToken = default);
}
