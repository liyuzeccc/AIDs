using AIDs.Shared.Shared.Mcp.Protocol;
using System.Text.Json;

namespace AIDs.Shared.Shared.Mcp;

public interface IMcpClient
{
    Task<IReadOnlyList<McpTool>> ListToolsAsync(CancellationToken cancellationToken = default);
    Task<JsonElement> CallToolAsync(string name, JsonElement arguments, CancellationToken cancellationToken = default);
}
