namespace AIDs.Shared.Shared.Mcp;

/// <summary>
/// MCP 客户端解析器接口 - 用于根据服务名称获取 MCP 客户端
/// </summary>
public interface IMcpClientResolver
{
    /// <summary>
    /// 根据服务名称获取 MCP 客户端
    /// </summary>
    /// <param name="serviceName">MCP 服务名称</param>
    /// <returns>MCP 客户端实例，不存在则返回 null</returns>
    IMcpClient? GetMcpClient(string serviceName);

    /// <summary>
    /// 获取所有已注册的 MCP 服务名称
    /// </summary>
    /// <returns>服务列表</returns>
    IReadOnlyCollection<string> GetRegisteredServiceNames();

    /// <summary>
    /// 检查指定名称 MCP 服务是否存在
    /// </summary>
    /// <param name="serviceName">服务名称</param>
    /// <returns>是否存在</returns>
    bool HasService(string serviceName);
}
