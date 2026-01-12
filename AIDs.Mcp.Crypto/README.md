# Crypto MCP Server

一个基于 [Model Context Protocol (MCP)](https://modelcontextprotocol.io/) 的加密工具服务器，提供 AES 加密、哈希、编码等常用加密功能。

## 特性

- ? 使用官方 **ModelContextProtocol** SDK
- ? 支持 **Stdio** 传输
- ? 提供 11 个加密工具
- ? 异步方法实现
- ? 自带自测功能

## 可用工具

| 工具名称 | 描述 |
|---------|------|
| `crypto.aes_encrypt` | AES-CBC 加密 |
| `crypto.aes_decrypt` | AES-CBC 解密 |
| `crypto.hmac_sha256` | HMAC-SHA256 签名 |
| `crypto.sha256` | SHA256 哈希 |
| `crypto.md5` | MD5 哈希 |
| `crypto.generate_key` | 生成随机密钥 |
| `crypto.api_signature` | 生成 API 签名 |
| `crypto.base64_encode` | Base64 编码 |
| `crypto.base64_decode` | Base64 解码 |
| `crypto.url_encode` | URL 编码 |
| `crypto.url_decode` | URL 解码 |

## 安装

### 1. 构建项目

```bash
cd AIDs.Mcp.Crypto
dotnet build -c Release
```

### 2. 配置 MCP 客户端

#### Claude Desktop 配置

编辑 Claude Desktop 配置文件 (`%APPDATA%\Claude\claude_desktop_config.json`):

```json
{
  "mcpServers": {
    "crypto": {
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "F:\\AI\\AIDs\\AIDs\\AIDs.Mcp.Crypto\\AIDs.Mcp.Crypto.csproj"
      ]
    }
  }
}
```

或者使用编译后的可执行文件:

```json
{
  "mcpServers": {
    "crypto": {
      "command": "F:\\AI\\AIDs\\AIDs\\AIDs.Mcp.Crypto\\bin\\Release\\net10.0\\crypto-mcp-server.exe",
      "args": []
    }
  }
}
```

#### 其他 MCP 客户端

参考上述配置格式，将 `command` 和 `args` 调整为相应的执行命令。

## 使用示例

### 1. AES 加密/解密

```
加密文本 "Hello, World!" 使用密钥 "1234567890123456"
```

AI 助手会调用 `crypto.aes_encrypt` 工具，返回加密后的密文。

### 2. 生成哈希

```
计算 "hello" 的 SHA256 哈希值
```

AI 助手会调用 `crypto.sha256` 工具。

### 3. Base64 编码

```
将 "Hello" 进行 Base64 编码
```

AI 助手会调用 `crypto.base64_encode` 工具。

## 命令行选项

```bash
# 显示帮助
dotnet run -- --help

# 显示版本
dotnet run -- --version

# 列出所有工具
dotnet run -- --list-tools

# 运行自测
dotnet run -- --test
```

## 技术栈

- **.NET 10**
- **ModelContextProtocol SDK** (0.5.0-preview.1)
- **Microsoft.Extensions.Hosting**

## 架构

该服务器使用 ModelContextProtocol SDK 的 Attribute-based API:

- `[McpServerToolType]` - 标记工具类
- `[McpServerTool]` - 标记工具方法
- `[Description]` - 为参数和方法添加描述

所有工具方法都是异步的 (`async Task<object>`)，并返回统一的 JSON 响应格式。

## 开发

### 添加新工具

1. 在 `CryptoTools` 类中添加新方法
2. 使用 `[McpServerTool]` 特性标记
3. 添加 `[Description]` 描述
4. 返回 `object` 类型的结果

示例:

```csharp
[McpServerTool, Description("你的工具描述")]
public async Task<object> YourToolAsync(
    [Description("参数描述")] string param1)
{
    try
    {
        // 你的逻辑
        return new { success = true, result = "..." };
    }
    catch (Exception ex)
    {
        return new { success = false, error = ex.Message };
    }
}
```

## 许可

MIT License

## 贡献

欢迎提交 Issue 和 Pull Request！
